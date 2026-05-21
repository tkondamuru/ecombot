using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using Microsoft.Extensions.Logging;
using EcomBot.Api.Models;

namespace EcomBot.Api.Services
{
    public interface IAgentService
    {
        Task<string> GetResponseAsync(string userInput, string telegramId);
        Task EnrichMenuAsync();
    }

    public class AgentService : IAgentService
    {
        private readonly ChatClient _chatClient;
        private readonly IChatService _chatService;
        private readonly ICartService _cartService;
        private readonly IOrderService _orderService;
        private readonly IMenuService _menuService;
        private readonly ILogger<AgentService> _logger;

        public AgentService(
            IChatService chatService, 
            ICartService cartService, 
            IOrderService orderService, 
            IMenuService menuService,
            ILogger<AgentService> logger)
        {
            _chatService = chatService;
            _cartService = cartService;
            _orderService = orderService;
            _menuService = menuService;
            _logger = logger;

            // Seed raw menu and default metadata if empty
            _menuService.SeedMenuAsync().GetAwaiter().GetResult();

            // Setup OpenAI Client
            var endpoint = Environment.GetEnvironmentVariable("AzureOpenAIEndpoint");
            var key = Environment.GetEnvironmentVariable("AzureOpenAIKey");
            var deploymentName = Environment.GetEnvironmentVariable("AzureOpenAIDeployment") ?? "gpt-4o";

            if (!string.IsNullOrEmpty(endpoint) && !string.IsNullOrEmpty(key))
            {
                var azureClient = new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(key));
                _chatClient = azureClient.GetChatClient(deploymentName);
            }
            else
            {
                _logger.LogWarning("Azure OpenAI Client is not configured. Missing environment variables.");
            }
        }

        public async Task<string> GetResponseAsync(string userInput, string telegramId)
        {
            if (_chatClient == null)
            {
                return "System Error: AI brain is not configured.";
            }

            try
            {
                // 1. Save User Message to History
                await _chatService.AddMessageAsync(telegramId, "user", userInput);

                // Intercept Cart and Orders commands
                string cleanInput = userInput.Trim().ToLowerInvariant();
                if (cleanInput == "cart" || cleanInput == "/cart")
                {
                    string cartResponse = await GetUserFriendlyCartSummaryAsync(telegramId);
                    await _chatService.AddMessageAsync(telegramId, "assistant", cartResponse);
                    return cartResponse;
                }
                else if (cleanInput == "orders" || cleanInput == "/orders")
                {
                    string ordersResponse = await GetUserFriendlyOrdersSummaryAsync(telegramId);
                    await _chatService.AddMessageAsync(telegramId, "assistant", ordersResponse);
                    return ordersResponse;
                }

                // Check for generic greetings
                if (IsGenericGreeting(userInput))
                {
                    string greetingResponse = "Hello! I am your restaurant bot assistant for The Mintt. I can help you search our menu, manage your cart, and place orders. How can I help you today?";
                    await _chatService.AddMessageAsync(telegramId, "assistant", greetingResponse);
                    return greetingResponse;
                }

                // 2. Fetch Conversation History
                var history = await _chatService.GetHistoryAsync(telegramId, limit: 15);

                // Load menu and metadata dynamically from Table Storage
                var rawMenu = await _menuService.GetMenuAsync();
                var metadataDefs = await _menuService.GetMetadataDefinitionsAsync();

                var menuCategories = rawMenu
                    .GroupBy(i => i.Category)
                    .Select(g => new MenuCategory
                    {
                        Category = g.Key,
                        Items = g.Select(i => new MenuItem
                        {
                            Name = i.Name,
                            Price = i.Price,
                            Description = i.Description,
                            Metadata = JsonSerializer.Deserialize<Dictionary<string, bool>>(i.MetadataJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new Dictionary<string, bool>()
                        }).ToList()
                    }).ToList();

                // Dynamic properties dictionary for search_menu tool parameters
                var searchMenuProperties = new Dictionary<string, object>
                {
                    { "query", new { type = "string", description = "Search query, e.g. samosa, chicken, biryani, naan" } },
                    { "category", new { type = "string", description = "Filter by category, e.g. Vegetarian Starters, Biryanis, Drinks" } }
                };

                foreach (var kvp in metadataDefs)
                {
                    searchMenuProperties[kvp.Key] = new { type = "boolean", description = kvp.Value };
                }

                // 3. Build Chat Messages List
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage(GetSystemPrompt())
                };

                foreach (var msg in history)
                {
                    if (msg.Role == "user") messages.Add(new UserChatMessage(msg.Content));
                    else if (msg.Role == "assistant") messages.Add(new AssistantChatMessage(msg.Content));
                    else if (msg.Role == "tool") 
                    {
                        // Note: In Azure OpenAI v2, tool messages require toolCallId. For simple history rehydration, 
                        // assistant context is usually enough, but we can include tool messages if needed.
                    }
                }

                // 4. Define Tools
                var options = new ChatCompletionOptions
                {
                    Tools = {
                        ChatTool.CreateFunctionTool(
                            "search_menu",
                            "Search the restaurant menu by query, category, or dietary/item metadata tags.",
                            BinaryData.FromObjectAsJson(new {
                                type = "object",
                                properties = searchMenuProperties
                            })
                        ),
                        ChatTool.CreateFunctionTool(
                            "add_to_cart",
                            "Add an item from the menu to the user's shopping cart.",
                            BinaryData.FromObjectAsJson(new {
                                type = "object",
                                properties = new {
                                    item_name = new { type = "string", description = "Exact name of the item from the menu, e.g. Samosa, Garlic Naan" },
                                    quantity = new { type = "integer", description = "Number of items to add" },
                                    spice_level = new { type = "string", description = "Mild, Medium, Hot, Extra Hot (if applicable)" },
                                    special_instructions = new { type = "string", description = "Any special preparation instructions" }
                                },
                                required = new[] { "item_name", "quantity" }
                            })
                        ),
                        ChatTool.CreateFunctionTool(
                            "remove_from_cart",
                            "Remove an item from the user's shopping cart.",
                            BinaryData.FromObjectAsJson(new {
                                type = "object",
                                properties = new {
                                    item_name = new { type = "string", description = "Exact name of the item to remove" }
                                },
                                required = new[] { "item_name" }
                            })
                        ),
                        ChatTool.CreateFunctionTool(
                            "get_cart_summary",
                            "Get the current contents of the user's shopping cart including total price.",
                            BinaryData.FromObjectAsJson(new { type = "object", properties = new { } })
                        ),
                        ChatTool.CreateFunctionTool(
                            "checkout",
                            "Place the order and finalize checkout.",
                            BinaryData.FromObjectAsJson(new {
                                type = "object",
                                properties = new {
                                    order_type = new { type = "string", description = "Delivery or Pickup" }
                                },
                                required = new[] { "order_type" }
                            })
                        )
                    }
                };

                // 5. Execution Loop (Handle Tool Calls)
                _logger.LogInformation($"[Agent] Sending {messages.Count} messages to LLM for initial completion.");
                var completion = await _chatClient.CompleteChatAsync(messages, options);

                while (completion.Value.FinishReason == ChatFinishReason.ToolCalls)
                {
                    // Add assistant tool call request to messages
                    messages.Add(new AssistantChatMessage(completion.Value));

                    foreach (var toolCall in completion.Value.ToolCalls)
                    {
                        _logger.LogInformation($"[Agent] LLM requested Tool: {toolCall.FunctionName} with args: {toolCall.FunctionArguments}");
                        string resultJson = "";
                        try
                        {
                            if (toolCall.FunctionName == "search_menu")
                            {
                                var args = JsonSerializer.Deserialize<SearchMenuArgs>(toolCall.FunctionArguments, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new SearchMenuArgs();
                                resultJson = SearchMenu(menuCategories, args.query, args.category, args.ExtraArgs);
                            }
                            else if (toolCall.FunctionName == "add_to_cart")
                            {
                                var args = JsonSerializer.Deserialize<AddToCartArgs>(toolCall.FunctionArguments, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new AddToCartArgs();
                                resultJson = await AddToCartAsync(telegramId, args, menuCategories);
                            }
                            else if (toolCall.FunctionName == "remove_from_cart")
                            {
                                var args = JsonSerializer.Deserialize<RemoveFromCartArgs>(toolCall.FunctionArguments, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new RemoveFromCartArgs();
                                resultJson = await RemoveFromCartAsync(telegramId, args.item_name);
                            }
                            else if (toolCall.FunctionName == "get_cart_summary")
                            {
                                resultJson = await GetCartSummaryAsync(telegramId);
                            }
                            else if (toolCall.FunctionName == "checkout")
                            {
                                var args = JsonSerializer.Deserialize<CheckoutArgs>(toolCall.FunctionArguments, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new CheckoutArgs();
                                resultJson = await CheckoutAsync(telegramId, args.order_type);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, $"Error executing tool {toolCall.FunctionName}");
                            resultJson = JsonSerializer.Serialize(new { error = ex.Message });
                        }

                        if (toolCall.FunctionName == "search_menu")
                        {
                            _logger.LogInformation($"[Agent] Tool Result ({toolCall.FunctionName}): [Menu Search JSON results sent to LLM]");
                        }
                        else
                        {
                            _logger.LogInformation($"[Agent] Tool Result ({toolCall.FunctionName}): {resultJson}");
                        }

                        messages.Add(new ToolChatMessage(toolCall.Id, resultJson));
                    }

                    _logger.LogInformation($"[Agent] Sending LLM the tool results to continue conversation...");
                    // Call LLM again with tool results
                    completion = await _chatClient.CompleteChatAsync(messages, options);
                }

                string finalResponse = completion.Value.Content[0].Text;

                // 6. Save Assistant Response to History
                await _chatService.AddMessageAsync(telegramId, "assistant", finalResponse);

                return finalResponse;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting response from OpenAI Agent.");
                return "Sorry, I am having trouble connecting to my kitchen brain right now.";
            }
        }

        private string GetSystemPrompt()
        {
            return @"You are an expert, friendly AI Maitre D' for 'The Mintt', an authentic Indian Restaurant.
Your goal is to assist customers in exploring the menu, customizing their dishes, managing their cart, and placing orders.

IMPORTANT RULES:
1. Always check the menu using 'search_menu' before confirming an item exists or quoting a price.
2. When searching the menu, use the specific boolean filters (e.g., is_veg, is_non_veg, is_appetizer, is_curry, is_rice, is_bread) if they match the user's dietary preferences or categories.
3. When adding items to the cart, ask the user for any necessary customizations like Spice Level (Mild, Medium, Hot) if applicable (e.g., for curries, biryanis).
4. Always confirm with the user after adding items to the cart or removing them.
5. If the user asks to checkout or place the order, call the 'checkout' tool.
6. Keep your tone warm, welcoming, and hospitable.
7. If a user asks for recommendations (e.g. meal for 4 under $50), search the menu, do the math, and suggest a wonderful combination!";
        }

        // --- Tool Implementations ---

        private static bool IsFuzzyMatch(string targetText, string queryText)
        {
            if (string.IsNullOrEmpty(targetText) || string.IsNullOrEmpty(queryText))
                return false;

            return targetText.Contains(queryText, StringComparison.OrdinalIgnoreCase);
        }

        private string SearchMenu(List<MenuCategory> menu, string? query, string? category, Dictionary<string, object>? extraArgs)
        {
            var results = new List<object>();

            foreach (var cat in menu)
            {
                if (!string.IsNullOrEmpty(category) && !cat.Category.Contains(category, StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (var item in cat.Items)
                {
                    // 1. Process dynamic metadata filters from ExtraArgs
                    bool matchesMetadata = true;
                    if (extraArgs != null)
                    {
                        foreach (var kvp in extraArgs)
                        {
                            if (kvp.Value is JsonElement elem)
                            {
                                if (elem.ValueKind == JsonValueKind.True)
                                {
                                    if (!item.Metadata.TryGetValue(kvp.Key, out bool val) || !val)
                                    {
                                        matchesMetadata = false;
                                        break;
                                    }
                                }
                                else if (elem.ValueKind == JsonValueKind.False)
                                {
                                    if (item.Metadata.TryGetValue(kvp.Key, out bool val) && val)
                                    {
                                        matchesMetadata = false;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    if (!matchesMetadata) continue;

                    // 2. General Search Query (using Fuzzy Word Matching)
                    if (!string.IsNullOrEmpty(query))
                    {
                        string combinedText = $"{item.Name} {item.Description} {cat.Category}";
                        if (!IsFuzzyMatch(combinedText, query)) continue;
                    }

                    // Flatten metadata properties into the response for the LLM to inspect
                    var resultItem = new Dictionary<string, object>
                    {
                        { "Category", cat.Category },
                        { "Name", item.Name },
                        { "Price", item.Price },
                        { "Description", item.Description }
                    };

                    foreach (var kvp in item.Metadata)
                    {
                        resultItem[kvp.Key] = kvp.Value;
                    }

                    results.Add(resultItem);
                }
            }

            return JsonSerializer.Serialize(results);
        }

        private async Task<string> AddToCartAsync(string telegramId, AddToCartArgs args, List<MenuCategory> menu)
        {
            if (string.IsNullOrEmpty(args.item_name)) return JsonSerializer.Serialize(new { error = "Item name is required" });

            // Find item price from menu
            var menuItem = menu.SelectMany(c => c.Items).FirstOrDefault(i => i.Name.Equals(args.item_name, StringComparison.OrdinalIgnoreCase));
            if (menuItem == null)
            {
                menuItem = menu.SelectMany(c => c.Items).FirstOrDefault(i => IsFuzzyMatch(i.Name, args.item_name));
            }

            if (menuItem == null) return JsonSerializer.Serialize(new { error = $"Item '{args.item_name}' not found on the menu." });

            double price = 0;
            if (double.TryParse(menuItem.Price.Replace("$", "").Trim(), out double p)) price = p;

            var cartItem = new CartItem
            {
                ItemId = menuItem.Name, // Using Name as unique ID
                Name = menuItem.Name,
                Price = price,
                Quantity = args.quantity > 0 ? args.quantity : 1,
                SpiceLevel = args.spice_level,
                SpecialInstructions = args.special_instructions
            };

            var updatedCart = await _cartService.AddItemAsync(telegramId, cartItem);
            return JsonSerializer.Serialize(new { success = true, item_added = cartItem, cart_total_items = GetCartItemCount(updatedCart) });
        }

        private async Task<string> RemoveFromCartAsync(string telegramId, string? itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return JsonSerializer.Serialize(new { error = "Item name is required" });

            var cart = await _cartService.GetCartAsync(telegramId);
            var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();

            var existing = items.FirstOrDefault(i => i.Name.Equals(itemName, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = items.FirstOrDefault(i => IsFuzzyMatch(i.Name, itemName));
            }

            if (existing != null)
            {
                var updatedCart = await _cartService.RemoveItemAsync(telegramId, existing.ItemId);
                return JsonSerializer.Serialize(new { success = true, item_removed = existing.Name, cart_total_items = GetCartItemCount(updatedCart) });
            }

            return JsonSerializer.Serialize(new { error = $"Item '{itemName}' not found in your cart." });
        }

        private async Task<string> GetCartSummaryAsync(string telegramId)
        {
            var cart = await _cartService.GetCartAsync(telegramId);
            var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();
            double total = items.Sum(i => i.Price * i.Quantity);

            return JsonSerializer.Serialize(new {
                items = items,
                subtotal = total,
                estimated_tax = Math.Round(total * 0.08, 2),
                total = Math.Round(total * 1.08, 2)
            });
        }

        private async Task<string> CheckoutAsync(string telegramId, string? orderType)
        {
            var cart = await _cartService.GetCartAsync(telegramId);
            var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();

            if (!items.Any()) return JsonSerializer.Serialize(new { error = "Cart is empty. Cannot checkout." });

            double total = Math.Round(items.Sum(i => i.Price * i.Quantity) * 1.08, 2); // Including 8% tax

            var order = await _orderService.CreateOrderAsync(telegramId, items, total, orderType ?? "Delivery");
            await _cartService.ClearCartAsync(telegramId);

            return JsonSerializer.Serialize(new {
                success = true,
                order_number = order.RowKey,
                total_paid = order.TotalPrice,
                status = order.Status,
                message = $"Order {order.RowKey} has been placed successfully for {order.OrderType}!"
            });
        }

        private int GetCartItemCount(CartEntity cart)
        {
            var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();
            return items.Sum(i => i.Quantity);
        }

        private bool IsGenericGreeting(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;

            // Trim, lowercase, and strip punctuation
            string clean = input.Trim().ToLowerInvariant();
            clean = new string(clean.Where(c => !char.IsPunctuation(c)).ToArray()).Trim();

            if (string.IsNullOrEmpty(clean)) return false;

            var greetings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "hi", "hello", "hey", "hola", "howdy", "greetings", "yo",
                "good morning", "good afternoon", "good evening", "hello there", "hi there",
                "start", "help"
            };

            return greetings.Contains(clean);
        }

        private async Task<string> GetUserFriendlyCartSummaryAsync(string telegramId)
        {
            var cart = await _cartService.GetCartAsync(telegramId);
            var items = JsonSerializer.Deserialize<List<CartItem>>(cart.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();

            if (items == null || !items.Any())
            {
                return "🛒 Your cart is currently empty. You can explore our menu by asking me to search the menu!";
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("🛒 Your Cart Summary:");
            sb.AppendLine("-----------------------------------");
            foreach (var item in items)
            {
                string customization = "";
                if (!string.IsNullOrEmpty(item.SpiceLevel)) customization += $" (Spice: {item.SpiceLevel})";
                if (!string.IsNullOrEmpty(item.SpecialInstructions)) customization += $" [{item.SpecialInstructions}]";
                
                sb.AppendLine($"- {item.Name} x{item.Quantity}{customization} - ${item.Price * item.Quantity:F2}");
            }
            sb.AppendLine("-----------------------------------");
            double subtotal = items.Sum(i => i.Price * i.Quantity);
            double tax = Math.Round(subtotal * 0.08, 2);
            double total = Math.Round(subtotal * 1.08, 2);
            
            sb.AppendLine($"Subtotal: ${subtotal:F2}");
            sb.AppendLine($"Tax (8%): ${tax:F2}");
            sb.AppendLine($"Total: ${total:F2}");
            sb.AppendLine();
            sb.AppendLine("Type 'checkout' or say 'I want to place my order' to finalize your order!");

            return sb.ToString();
        }

        private async Task<string> GetUserFriendlyOrdersSummaryAsync(string telegramId)
        {
            var orders = await _orderService.GetUserOrdersAsync(telegramId);

            if (orders == null || !orders.Any())
            {
                return "📋 You have not placed any orders yet. Once you place an order, it will appear here!";
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("📋 Your Order History (Last 5 orders):");
            sb.AppendLine("-----------------------------------");
            foreach (var order in orders.Take(5))
            {
                var items = JsonSerializer.Deserialize<List<CartItem>>(order.ItemsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<CartItem>();
                string itemsSummary = string.Join(", ", items.Select(i => $"{i.Name} x{i.Quantity}"));
                
                sb.AppendLine($"• Order #{order.RowKey} ({order.OrderType})");
                sb.AppendLine($"  Date: {order.CreatedAt.ToLocalTime():MM/dd/yyyy hh:mm tt}");
                sb.AppendLine($"  Status: {order.Status}");
                sb.AppendLine($"  Items: {itemsSummary}");
                sb.AppendLine($"  Total: ${order.TotalPrice:F2}");
                sb.AppendLine();
            }

            return sb.ToString();
        }

        public async Task EnrichMenuAsync()
        {
            _logger.LogInformation("Starting LLM-powered menu enrichment...");

            // 1. Load raw items and metadata definitions from Table Storage
            var rawItems = await _menuService.GetMenuAsync();
            var metadataDefs = await _menuService.GetMetadataDefinitionsAsync();

            if (!rawItems.Any() || !metadataDefs.Any())
            {
                _logger.LogWarning("No menu items or metadata definitions found in Table Storage. Enrichment skipped.");
                return;
            }

            // 2. Prepare the prompt for gpt-4o-mini
            int batchSize = 30;
            for (int i = 0; i < rawItems.Count; i += batchSize)
            {
                var batch = rawItems.Skip(i).Take(batchSize).ToList();
                
                var prompt = new StringBuilder();
                prompt.AppendLine("You are an AI data categorizer for an Indian Restaurant menu.");
                prompt.AppendLine("You must analyze the list of menu items and output a JSON array of objects.");
                prompt.AppendLine("Each object in the array MUST contain the following properties:");
                prompt.AppendLine("- \"name\": The exact name of the menu item.");
                prompt.AppendLine("- \"metadata\": A JSON object containing the boolean flags (true/false) for each of the following keys:");
                
                foreach (var kvp in metadataDefs)
                {
                    prompt.AppendLine($"  * \"{kvp.Key}\": {kvp.Value}");
                }
                
                prompt.AppendLine();
                prompt.AppendLine("Rules:");
                prompt.AppendLine("1. Analyze the item's name, category, and description to decide the boolean values (true or false).");
                prompt.AppendLine("2. Be extremely precise. For example, Paneer is vegetarian (is_veg=true). Chicken is non-vegetarian (is_non_veg=true, is_veg=false).");
                prompt.AppendLine("3. Starters/appetizers are usually 'is_appetizer=true'. If dry, 'is_dry=true'. If gravy, 'is_gravy=true'.");
                prompt.AppendLine("4. Respond ONLY with the raw JSON array. Do not include markdown formatting or backticks (e.g. no ```json).");
                prompt.AppendLine();
                prompt.AppendLine("Items to categorize:");
                
                var itemsListJson = JsonSerializer.Serialize(batch.Select(b => new { b.Name, b.Category, b.Description }));
                prompt.AppendLine(itemsListJson);

                string responseText = "";
                try
                {
                    var response = await _chatClient.CompleteChatAsync(prompt.ToString());
                    responseText = response.Value.Content[0].Text.Trim();
                    
                    // Strip markdown fence if present
                    if (responseText.StartsWith("```"))
                    {
                        var lines = responseText.Split('\n');
                        if (lines.Length > 2)
                        {
                            responseText = string.Join("\n", lines.Skip(1).Take(lines.Length - 2));
                        }
                    }

                    var enrichmentResults = JsonSerializer.Deserialize<List<LlmEnrichmentResult>>(responseText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (enrichmentResults != null)
                    {
                        foreach (var result in enrichmentResults)
                        {
                            var dbItem = batch.FirstOrDefault(b => b.Name.Equals(result.Name, StringComparison.OrdinalIgnoreCase));
                            if (dbItem != null)
                            {
                                dbItem.MetadataJson = JsonSerializer.Serialize(result.Metadata);
                                await _menuService.UpdateMenuItemAsync(dbItem);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Error enriching batch starting at index {i}. Raw LLM Response: {responseText}");
                }
            }

            _logger.LogInformation("LLM-powered menu enrichment completed successfully!");
        }

        private class LlmEnrichmentResult
        {
            public string Name { get; set; } = string.Empty;
            public Dictionary<string, bool> Metadata { get; set; } = new Dictionary<string, bool>();
        }
    }

    // --- Helper Argument Classes for Tool Deserialization ---
    public class SearchMenuArgs 
    { 
        public string? query { get; set; } 
        public string? category { get; set; } 
        
        [System.Text.Json.Serialization.JsonExtensionData]
        public Dictionary<string, object>? ExtraArgs { get; set; }
    }
    public class AddToCartArgs { public string? item_name { get; set; } public int quantity { get; set; } public string? spice_level { get; set; } public string? special_instructions { get; set; } }
    public class RemoveFromCartArgs { public string? item_name { get; set; } }
    public class CheckoutArgs { public string? order_type { get; set; } }

    public class MenuCategory
    {
        public string Category { get; set; } = string.Empty;
        public List<MenuItem> Items { get; set; } = new List<MenuItem>();
    }

    public class MenuItem
    {
        public string Name { get; set; } = string.Empty;
        public string Price { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public Dictionary<string, bool> Metadata { get; set; } = new Dictionary<string, bool>();
    }
}
