using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Stripe;
using Stripe.Checkout;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using EcomBot.Api.Services;
using EcomBot.Api.Models;

namespace EcomBot.Api.Functions
{
    public class StripeWebhookFunction
    {
        private readonly ILogger<StripeWebhookFunction> _logger;
        private readonly ICartService _cartService;
        private readonly IOrderService _orderService;
        private readonly ITelegramBotClient _botClient;

        public StripeWebhookFunction(
            ILogger<StripeWebhookFunction> logger,
            ICartService cartService,
            IOrderService orderService,
            ITelegramBotClient botClient)
        {
            _logger = logger;
            _cartService = cartService;
            _orderService = orderService;
            _botClient = botClient;
        }

        [Function("StripeWebhook")]
        public async Task<IActionResult> Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "stripe/webhook")] HttpRequest req)
        {
            _logger.LogInformation("Stripe webhook received.");

            string json = await new StreamReader(req.Body).ReadToEndAsync();
            Event stripeEvent;

            var webhookSecret = Environment.GetEnvironmentVariable("StripeWebhookSecret") ?? "";
            
            try
            {
                if (!string.IsNullOrEmpty(webhookSecret))
                {
                    var signatureHeader = req.Headers["Stripe-Signature"];
                    stripeEvent = EventUtility.ConstructEvent(json, signatureHeader, webhookSecret);
                }
                else
                {
                    // Fallback to signature-less parsing for easy test setups
                    stripeEvent = EventUtility.ParseEvent(json);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Stripe webhook signature validation or parsing failed.");
                return new BadRequestResult();
            }

            if (stripeEvent.Type == "checkout.session.completed")
            {
                var session = stripeEvent.Data.Object as Session;
                if (session == null)
                {
                    _logger.LogWarning("Stripe session was null in checkout.session.completed event.");
                    return new OkResult();
                }

                _logger.LogInformation("Processing successful payment session {SessionId}", session.Id);

                // Extract metadata
                session.Metadata.TryGetValue("telegram_id", out var telegramId);
                session.Metadata.TryGetValue("chat_id", out var chatIdStr);
                session.Metadata.TryGetValue("order_type", out var orderType);

                if (string.IsNullOrEmpty(telegramId) || string.IsNullOrEmpty(chatIdStr) || !long.TryParse(chatIdStr, out var chatId))
                {
                    _logger.LogWarning("Stripe Session {SessionId} metadata was incomplete or missing required fields.", session.Id);
                    return new OkResult();
                }

                orderType ??= "Pickup";

                try
                {
                    // Fetch cart items to create the order
                    var cart = await _cartService.GetCartAsync(telegramId);
                    var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();

                    if (items.Count == 0)
                    {
                        _logger.LogWarning("Checkout session complete, but cart is empty for user {TelegramId}!", telegramId);
                        await _botClient.SendMessage(
                            chatId: chatId,
                            text: "Payment received successfully, but your cart was empty. If this was an error, please contact customer support."
                        );
                        return new OkResult();
                    }

                    // Stripe session.AmountTotal is in cents, convert to decimal/double
                    double totalPaid = (double)(session.AmountTotal ?? 0) / 100.0;

                    // Create order in DB
                    var order = await _orderService.CreateOrderAsync(telegramId, items, totalPaid, orderType);

                    // Mark order as paid
                    await _orderService.UpdateOrderStatusAsync(order.RowKey, "Paid");

                    // Clear user's cart
                    await _cartService.ClearCartAsync(telegramId);

                    // Send receipt and confirmation message to the Telegram user
                    var sb = new System.Text.StringBuilder();
                    sb.AppendLine("🎉 *Payment Successful!*");
                    sb.AppendLine("Thank you, your order has been placed successfully.");
                    sb.AppendLine();
                    sb.AppendLine($"*Order Number:* `{order.RowKey}`");
                    sb.AppendLine($"*Order Type:* `{order.OrderType}`");
                    sb.AppendLine($"*Total Paid:* `${totalPaid:F2}`");
                    sb.AppendLine();
                    sb.AppendLine("👨‍🍳 The kitchen has received your order and is preparing it. We will notify you here when it's ready for pickup!");

                    var replyMarkup = new ReplyKeyboardMarkup(new[]
                    {
                        new KeyboardButton[]
                        {
                            new KeyboardButton("Cart"),
                            new KeyboardButton("Orders")
                        }
                    })
                    {
                        ResizeKeyboard = true
                    };

                    await _botClient.SendMessage(
                        chatId: chatId,
                        text: sb.ToString(),
                        parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                        replyMarkup: replyMarkup
                    );

                    _logger.LogInformation("Successfully completed order {OrderId} for Telegram user {TelegramId}", order.RowKey, telegramId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error finalizing order for session {SessionId}", session.Id);
                    await _botClient.SendMessage(
                        chatId: chatId,
                        text: "Your payment was processed, but we encountered an error recording your order. Please contact support immediately."
                    );
                }
            }

            return new OkResult();
        }
    }
}
