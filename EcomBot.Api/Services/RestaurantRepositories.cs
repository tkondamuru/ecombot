using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Azure.Data.Tables;
using EcomBot.Api.Models;

namespace EcomBot.Api.Services
{
    // 1. Chat History Service
    public interface IChatService
    {
        Task<List<ChatMessageEntity>> GetHistoryAsync(string telegramId, int limit = 15);
        Task AddMessageAsync(string telegramId, string role, string content);
        Task ClearHistoryAsync(string telegramId);
    }

    public class ChatService : IChatService
    {
        private readonly TableClient _tableClient;

        public ChatService(TableServiceClient tableServiceClient)
        {
            _tableClient = tableServiceClient.GetTableClient("Conversations");
            _tableClient.CreateIfNotExists();
        }

        public async Task<List<ChatMessageEntity>> GetHistoryAsync(string telegramId, int limit = 15)
        {
            var query = _tableClient.QueryAsync<ChatMessageEntity>(filter: $"PartitionKey eq '{telegramId}'");
            var messages = new List<ChatMessageEntity>();

            await foreach (var entity in query)
            {
                messages.Add(entity);
            }

            // RowKey is inverted timestamp, so sorting by RowKey ascending gives latest first.
            // We take the limit, then reverse to return chronological order for the LLM.
            return messages.OrderBy(m => m.RowKey).Take(limit).Reverse().ToList();
        }

        public async Task AddMessageAsync(string telegramId, string role, string content)
        {
            // Inverted timestamp ensures latest messages appear at the top of Azure Table queries
            string rowKey = (DateTime.MaxValue.Ticks - DateTime.UtcNow.Ticks).ToString("D19");
            
            var entity = new ChatMessageEntity
            {
                PartitionKey = telegramId,
                RowKey = rowKey,
                Role = role,
                Content = content,
                CreatedAt = DateTimeOffset.UtcNow
            };

            await _tableClient.AddEntityAsync(entity);
        }

        public async Task ClearHistoryAsync(string telegramId)
        {
            var query = _tableClient.QueryAsync<ChatMessageEntity>(filter: $"PartitionKey eq '{telegramId}'");
            await foreach (var entity in query)
            {
                await _tableClient.DeleteEntityAsync(entity.PartitionKey, entity.RowKey);
            }
        }
    }

    // 2. Shopping Cart Service
    public interface ICartService
    {
        Task<CartEntity> GetCartAsync(string telegramId);
        Task<CartEntity> AddItemAsync(string telegramId, CartItem item);
        Task<CartEntity> RemoveItemAsync(string telegramId, string itemId);
        Task ClearCartAsync(string telegramId);
    }

    public class CartService : ICartService
    {
        private readonly TableClient _tableClient;

        public CartService(TableServiceClient tableServiceClient)
        {
            _tableClient = tableServiceClient.GetTableClient("Carts");
            _tableClient.CreateIfNotExists();
        }

        public async Task<CartEntity> GetCartAsync(string telegramId)
        {
            try
            {
                var response = await _tableClient.GetEntityAsync<CartEntity>("CART", telegramId);
                return response.Value;
            }
            catch (Azure.RequestFailedException ex) when (ex.Status == 404)
            {
                var newCart = new CartEntity { PartitionKey = "CART", RowKey = telegramId, UpdatedAt = DateTimeOffset.UtcNow };
                await _tableClient.UpsertEntityAsync(newCart);
                return newCart;
            }
        }

        public async Task<CartEntity> AddItemAsync(string telegramId, CartItem item)
        {
            var cart = await GetCartAsync(telegramId);
            var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();

            var existing = items.FirstOrDefault(i => i.ItemId == item.ItemId && i.SpiceLevel == item.SpiceLevel && i.SpecialInstructions == item.SpecialInstructions);
            if (existing != null)
            {
                existing.Quantity += item.Quantity;
            }
            else
            {
                items.Add(item);
            }

            cart.ItemsJson = JsonSerializer.Serialize(items);
            cart.UpdatedAt = DateTimeOffset.UtcNow;
            await _tableClient.UpsertEntityAsync(cart);
            return cart;
        }

        public async Task<CartEntity> RemoveItemAsync(string telegramId, string itemId)
        {
            var cart = await GetCartAsync(telegramId);
            var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();

            var itemToRemove = items.FirstOrDefault(i => i.ItemId == itemId);
            if (itemToRemove != null)
            {
                items.Remove(itemToRemove);
                cart.ItemsJson = JsonSerializer.Serialize(items);
                cart.UpdatedAt = DateTimeOffset.UtcNow;
                await _tableClient.UpsertEntityAsync(cart);
            }
            return cart;
        }

        public async Task ClearCartAsync(string telegramId)
        {
            var cart = await GetCartAsync(telegramId);
            cart.ItemsJson = "[]";
            cart.UpdatedAt = DateTimeOffset.UtcNow;
            await _tableClient.UpsertEntityAsync(cart);
        }
    }

    // 3. Order Service
    public interface IOrderService
    {
        Task<OrderEntity> CreateOrderAsync(string telegramId, List<CartItem> items, double totalPrice, string orderType);
        Task<OrderEntity?> GetOrderAsync(string orderNo);
        Task<List<OrderEntity>> GetUserOrdersAsync(string telegramId);
        Task UpdateOrderStatusAsync(string orderNo, string status);
    }

    public class OrderService : IOrderService
    {
        private readonly TableClient _tableClient;

        public OrderService(TableServiceClient tableServiceClient)
        {
            _tableClient = tableServiceClient.GetTableClient("Orders");
            _tableClient.CreateIfNotExists();
        }

        public async Task<OrderEntity> CreateOrderAsync(string telegramId, List<CartItem> items, double totalPrice, string orderType)
        {
            // Generate random 6-digit order number prefixed with 403-
            var random = new Random();
            string orderNo = $"403-{random.Next(100000, 999999)}";

            var order = new OrderEntity
            {
                PartitionKey = "ORDER",
                RowKey = orderNo,
                TelegramId = telegramId,
                ItemsJson = JsonSerializer.Serialize(items),
                TotalPrice = totalPrice,
                Status = "Placed",
                OrderType = orderType,
                CreatedAt = DateTimeOffset.UtcNow
            };

            await _tableClient.AddEntityAsync(order);
            return order;
        }

        public async Task<OrderEntity?> GetOrderAsync(string orderNo)
        {
            try
            {
                var response = await _tableClient.GetEntityAsync<OrderEntity>("ORDER", orderNo);
                return response.Value;
            }
            catch (Azure.RequestFailedException ex) when (ex.Status == 404)
            {
                return null;
            }
        }

        public async Task<List<OrderEntity>> GetUserOrdersAsync(string telegramId)
        {
            var query = _tableClient.QueryAsync<OrderEntity>(filter: $"PartitionKey eq 'ORDER' and TelegramId eq '{telegramId}'");
            var orders = new List<OrderEntity>();

            await foreach (var entity in query)
            {
                orders.Add(entity);
            }

            return orders.OrderByDescending(o => o.CreatedAt).ToList();
        }

        public async Task UpdateOrderStatusAsync(string orderNo, string status)
        {
            var order = await GetOrderAsync(orderNo);
            if (order != null)
            {
                order.Status = status;
                await _tableClient.UpsertEntityAsync(order);
            }
        }
    }
}
