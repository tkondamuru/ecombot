using System;
using System.Collections.Generic;
using Azure;
using Azure.Data.Tables;

namespace EcomBot.Api.Models
{
    // 1. Conversation History Table Entity
    public class ChatMessageEntity : ITableEntity
    {
        public string PartitionKey { get; set; } = string.Empty; // TelegramId
        public string RowKey { get; set; } = string.Empty;       // Inverted Timestamp (so latest is first) or Guid
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string Role { get; set; } = string.Empty;         // "user", "assistant", "system", "tool"
        public string Content { get; set; } = string.Empty;      // The actual message or tool call JSON
        public DateTimeOffset CreatedAt { get; set; }
    }

    // 2. Active Shopping Cart Table Entity
    public class CartEntity : ITableEntity
    {
        public string PartitionKey { get; set; } = "CART";
        public string RowKey { get; set; } = string.Empty;       // TelegramId
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string ItemsJson { get; set; } = "[]";            // JSON array of CartItem
        public DateTimeOffset UpdatedAt { get; set; }
    }

    public class CartItem
    {
        public string ItemId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public double Price { get; set; }
        public int Quantity { get; set; }
        public string? SpiceLevel { get; set; }                  // Mild, Medium, Hot
        public string? SpecialInstructions { get; set; }
    }

    // 3. Confirmed Order Table Entity
    public class OrderEntity : ITableEntity
    {
        public string PartitionKey { get; set; } = "ORDER";
        public string RowKey { get; set; } = string.Empty;       // OrderNo (e.g. 403-123456)
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string TelegramId { get; set; } = string.Empty;
        public string ItemsJson { get; set; } = "[]";            // JSON array of CartItem
        public double TotalPrice { get; set; }
        public string Status { get; set; } = "Placed";           // Placed, Preparing, OutForDelivery, Delivered
        public string OrderType { get; set; } = "Delivery";      // Pickup, Delivery
        public DateTimeOffset CreatedAt { get; set; }
    }

    // 4. Menu Item Table Entity
    public class MenuItemEntity : ITableEntity
    {
        public string PartitionKey { get; set; } = "MENU";
        public string RowKey { get; set; } = string.Empty;       // Unique ID/Slug of the item name
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Price { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string MetadataJson { get; set; } = "{}";          // JSON representation of Dictionary<string, bool>
    }

    // 5. Menu Metadata Property Entity
    public class MenuMetadataEntity : ITableEntity
    {
        public string PartitionKey { get; set; } = "METADATA";
        public string RowKey { get; set; } = string.Empty;       // Property Name, e.g. "is_veg"
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string Description { get; set; } = string.Empty;   // Explanation of filter
    }
}
