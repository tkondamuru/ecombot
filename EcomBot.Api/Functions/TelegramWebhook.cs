using System;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using EcomBot.Api.Services;
using EcomBot.Api.Models;
using Telegram.Bot.Types.Payments;
using Stripe;
using Stripe.Checkout;

namespace EcomBot.Api.Functions
{
    public class TelegramWebhook
    {
        private readonly ILogger<TelegramWebhook> _logger;
        private readonly ITelegramBotClient _botClient;
        private readonly IAgentService _agentService;
        private readonly ICartService _cartService;
        private readonly IOrderService _orderService;

        public TelegramWebhook(
            ILogger<TelegramWebhook> logger, 
            ITelegramBotClient botClient,
            IAgentService agentService,
            ICartService cartService,
            IOrderService orderService)
        {
            _logger = logger;
            _botClient = botClient;
            _agentService = agentService;
            _cartService = cartService;
            _orderService = orderService;
        }

        [Function("TelegramWebhook")]
        public async Task<IActionResult> Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = null)] HttpRequest req)
        {
            string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
            var update = JsonSerializer.Deserialize<Update>(requestBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (update == null) return new OkResult();

            try
            {
                if (update.Type == UpdateType.Message && update.Message?.Text != null)
                {
                    await HandleMessageAsync(update.Message);
                }
                else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
                {
                    await HandleCallbackQueryAsync(update.CallbackQuery);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing webhook update");
            }

            return new OkResult();
        }

        private async Task HandleMessageAsync(Message message)
        {
            var chatId = message.Chat.Id;
            var telegramId = message.From?.Id.ToString() ?? "";
            var text = message.Text?.Trim();

            if (string.IsNullOrEmpty(text)) return;

            // Route all text (including /start and greetings) to the LLM agent
            await _botClient.SendChatAction(chatId, ChatAction.Typing);
            var response = await _agentService.GetResponseAsync(text, telegramId);

            ReplyMarkup replyMarkup = new ReplyKeyboardMarkup(new[]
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

            // If the user viewed the cart or if the agent response prompts for checkout/finalizing
            if (text.Equals("Cart", StringComparison.OrdinalIgnoreCase) || 
                response.Contains("checkout", StringComparison.OrdinalIgnoreCase) || 
                response.Contains("finalize", StringComparison.OrdinalIgnoreCase))
            {
                // Attach inline button for pickup checkout option
                replyMarkup = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🛍️ Checkout for Pickup", "checkout:Pickup")
                    }
                });
            }

            await _botClient.SendMessage(
                chatId: chatId,
                text: response,
                replyMarkup: replyMarkup
            );
        }

        private async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery)
        {
            var chatId = callbackQuery.Message?.Chat.Id;
            if (chatId == null) return;

            var telegramId = callbackQuery.From.Id.ToString();
            var data = callbackQuery.Data;

            if (string.IsNullOrEmpty(data)) return;

            // Answer callback query to dismiss the loading state
            await _botClient.AnswerCallbackQuery(callbackQuery.Id);

            if (data.StartsWith("checkout:"))
            {
                var parts = data.Split(':');
                var orderType = parts.Length > 1 ? parts[1] : "Pickup";

                await _botClient.SendChatAction(chatId.Value, ChatAction.Typing);

                // Retrieve Stripe Secret Key
                var stripeSecretKey = Environment.GetEnvironmentVariable("StripeSecretKey") ?? "";
                if (string.IsNullOrEmpty(stripeSecretKey))
                {
                    _logger.LogError("StripeSecretKey is not configured!");
                    await _botClient.SendMessage(
                        chatId: chatId.Value,
                        text: "Payment system is currently offline. Please try again later or contact the restaurant."
                    );
                    return;
                }

                // Configure Stripe Client
                StripeConfiguration.ApiKey = stripeSecretKey;

                // Fetch current cart items
                var cart = await _cartService.GetCartAsync(telegramId);
                var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();

                if (items.Count == 0)
                {
                    await _botClient.SendMessage(
                        chatId: chatId.Value,
                        text: "Your cart is empty. Please add items to your cart first!"
                    );
                    return;
                }

                // Build line items for Stripe Checkout
                var lineItems = new List<SessionLineItemOptions>();
                double subtotal = 0;
                foreach (var item in items)
                {
                    subtotal += item.Price * item.Quantity;
                    lineItems.Add(new SessionLineItemOptions
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            UnitAmount = (long)Math.Round(item.Price * 100),
                            Currency = "usd",
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = item.Name,
                                Description = string.IsNullOrEmpty(item.SpiceLevel) ? null : $"Spice Level: {item.SpiceLevel}"
                            }
                        },
                        Quantity = item.Quantity
                    });
                }

                // Add 8% sales tax as a line item
                long taxAmountCents = (long)Math.Round(subtotal * 0.08 * 100);
                if (taxAmountCents > 0)
                {
                    lineItems.Add(new SessionLineItemOptions
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            UnitAmount = taxAmountCents,
                            Currency = "usd",
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = "Estimated Sales Tax (8%)"
                            }
                        },
                        Quantity = 1
                    });
                }

                // Create the Stripe Checkout Session
                string botUsername = Environment.GetEnvironmentVariable("TelegramBotUsername") ?? "";
                if (string.IsNullOrEmpty(botUsername))
                {
                    try
                    {
                        var me = await _botClient.GetMe();
                        botUsername = me.Username ?? "ecom_restaurant_bot";
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to dynamically retrieve Telegram Bot username, using default fallback.");
                        botUsername = "ecom_restaurant_bot";
                    }
                }
                string successUrl = $"https://t.me/{botUsername}";
                string cancelUrl = $"https://t.me/{botUsername}";

                var options = new SessionCreateOptions
                {
                    PaymentMethodTypes = new List<string> { "card" },
                    LineItems = lineItems,
                    Mode = "payment",
                    SuccessUrl = successUrl,
                    CancelUrl = cancelUrl,
                    Metadata = new Dictionary<string, string>
                    {
                        { "telegram_id", telegramId },
                        { "chat_id", chatId.Value.ToString() },
                        { "order_type", orderType }
                    }
                };

                var service = new SessionService();
                try
                {
                    var session = await service.CreateAsync(options);

                    // Send the Checkout payment link to the user
                    var inlineKeyboard = new InlineKeyboardMarkup(new[]
                    {
                        new[]
                        {
                            InlineKeyboardButton.WithUrl("💳 Click here to Pay", session.Url)
                        }
                    });

                    double totalAmount = subtotal * 1.08;
                    await _botClient.SendMessage(
                        chatId: chatId.Value,
                        text: $"🛒 *Order Total:* `${totalAmount:F2}` (including tax)\n\nPlease click the button below to complete your payment securely on Stripe.",
                        parseMode: ParseMode.Markdown,
                        replyMarkup: inlineKeyboard
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to create Stripe Checkout Session");
                    await _botClient.SendMessage(
                        chatId: chatId.Value,
                        text: "Failed to initialize payment checkout session. Please try again or contact support."
                    );
                }
            }
        }

        [Function("ResetBotMenu")]
        public async Task<IActionResult> ResetBotMenu(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "bot/reset")] HttpRequest req)
        {
            _logger.LogInformation("HTTP trigger: ResetBotMenu");
            try
            {
                // Clear custom commands
                await _botClient.DeleteMyCommands();

                // Reset the chat menu button to default
                await _botClient.SetChatMenuButton(menuButton: new MenuButtonDefault());

                return new OkObjectResult(new { success = true, message = "Telegram bot commands and Menu button reset successfully." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resetting Telegram bot menu");
                return new ObjectResult(new { success = false, error = ex.Message }) 
                { 
                    StatusCode = StatusCodes.Status500InternalServerError 
                };
            }
        }
    }
}
