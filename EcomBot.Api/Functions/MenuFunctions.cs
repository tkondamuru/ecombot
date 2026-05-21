using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using EcomBot.Api.Services;
using EcomBot.Api.Models;

namespace EcomBot.Api.Functions
{
    public class MenuFunctions
    {
        private readonly IMenuService _menuService;
        private readonly IAgentService _agentService;
        private readonly ILogger<MenuFunctions> _logger;

        public MenuFunctions(IMenuService menuService, IAgentService agentService, ILoggerFactory loggerFactory)
        {
            _menuService = menuService;
            _agentService = agentService;
            _logger = loggerFactory.CreateLogger<MenuFunctions>();
        }

        [Function("GetMenu")]
        public async Task<IActionResult> GetMenu(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "menu")] HttpRequest req)
        {
            _logger.LogInformation("HTTP trigger: GetMenu");
            var menu = await _menuService.GetMenuAsync();
            return new OkObjectResult(menu);
        }

        [Function("GetMetadataDefinitions")]
        public async Task<IActionResult> GetMetadataDefinitions(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "menu/metadata")] HttpRequest req)
        {
            _logger.LogInformation("HTTP trigger: GetMetadataDefinitions");
            var metadata = await _menuService.GetMetadataDefinitionsAsync();
            return new OkObjectResult(metadata);
        }

        [Function("UpdateMetadataDefinition")]
        public async Task<IActionResult> UpdateMetadataDefinition(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "menu/metadata")] HttpRequest req)
        {
            _logger.LogInformation("HTTP trigger: UpdateMetadataDefinition");
            
            try
            {
                string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var data = JsonSerializer.Deserialize<MetadataUpdateRequest>(requestBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (data == null || string.IsNullOrWhiteSpace(data.Property) || string.IsNullOrWhiteSpace(data.Description))
                {
                    return new BadRequestObjectResult("Property name and Description are required in JSON body: { \"property\": \"...\", \"description\": \"...\" }");
                }

                await _menuService.UpdateMetadataAsync(data.Property, data.Description);
                return new OkObjectResult(new { success = true, message = $"Metadata property '{data.Property}' updated successfully." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating metadata definition.");
                return new StatusCodeResult(StatusCodes.Status500InternalServerError);
            }
        }

        [Function("DeleteMetadataDefinition")]
        public async Task<IActionResult> DeleteMetadataDefinition(
            [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "menu/metadata/{property}")] HttpRequest req,
            string property)
        {
            _logger.LogInformation($"HTTP trigger: DeleteMetadataDefinition for property '{property}'");
            
            if (string.IsNullOrWhiteSpace(property))
            {
                return new BadRequestObjectResult("Property name parameter is required in route.");
            }

            try
            {
                await _menuService.DeleteMetadataAsync(property);
                return new OkObjectResult(new { success = true, message = $"Metadata property '{property}' deleted successfully." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting metadata definition.");
                return new StatusCodeResult(StatusCodes.Status500InternalServerError);
            }
        }

        [Function("EnrichMenu")]
        public async Task<IActionResult> EnrichMenu(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "menu/enrich")] HttpRequest req)
        {
            _logger.LogInformation("HTTP trigger: EnrichMenu");
            
            try
            {
                await _agentService.EnrichMenuAsync();
                return new OkObjectResult(new { success = true, message = "LLM menu enrichment completed successfully." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred during menu enrichment.");
                return new ObjectResult(new { success = false, error = ex.Message }) 
                { 
                    StatusCode = StatusCodes.Status500InternalServerError 
                };
            }
        }

        [Function("UpdateMenuItem")]
        public async Task<IActionResult> UpdateMenuItem(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "menu/item")] HttpRequest req)
        {
            _logger.LogInformation("HTTP trigger: UpdateMenuItem");
            try
            {
                string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var data = JsonSerializer.Deserialize<MenuItemUpdateRequest>(requestBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (data == null || string.IsNullOrWhiteSpace(data.RowKey) || data.Metadata == null)
                {
                    return new BadRequestObjectResult("RowKey and Metadata dictionary are required.");
                }

                // 1. Fetch existing item
                var items = await _menuService.GetMenuAsync();
                var existingItem = items.FirstOrDefault(i => i.RowKey.Equals(data.RowKey, StringComparison.OrdinalIgnoreCase));
                if (existingItem == null)
                {
                    return new NotFoundObjectResult($"Menu item with RowKey '{data.RowKey}' not found.");
                }

                // 2. Update metadata
                existingItem.MetadataJson = JsonSerializer.Serialize(data.Metadata);
                await _menuService.UpdateMenuItemAsync(existingItem);

                return new OkObjectResult(new { success = true, message = $"Item '{existingItem.Name}' updated successfully." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating menu item.");
                return new StatusCodeResult(StatusCodes.Status500InternalServerError);
            }
        }

        [Function("ManageMenu")]
        public async Task<IActionResult> ManageMenu(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "manage")] HttpRequest req)
        {
            _logger.LogInformation("HTTP trigger: ServeAdminPage");
            try
            {
                string filePath = Path.Combine(AppContext.BaseDirectory, "Web", "admin.html");
                if (!File.Exists(filePath))
                {
                    return new NotFoundObjectResult($"Admin HTML page not found at {filePath}");
                }

                string html = await File.ReadAllTextAsync(filePath);
                return new ContentResult
                {
                    Content = html,
                    ContentType = "text/html",
                    StatusCode = StatusCodes.Status200OK
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error serving admin page.");
                return new StatusCodeResult(StatusCodes.Status500InternalServerError);
            }
        }

        private class MetadataUpdateRequest
        {
            public string Property { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
        }

        private class MenuItemUpdateRequest
        {
            public string RowKey { get; set; } = string.Empty;
            public System.Collections.Generic.Dictionary<string, bool> Metadata { get; set; } = new();
        }
    }
}
