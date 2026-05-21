using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Azure.Data.Tables;
using EcomBot.Api.Models;
using Microsoft.Extensions.Logging;

namespace EcomBot.Api.Services
{
    public interface IMenuService
    {
        Task SeedMenuAsync();
        Task<List<MenuItemEntity>> GetMenuAsync();
        Task<Dictionary<string, string>> GetMetadataDefinitionsAsync();
        Task UpdateMenuItemAsync(MenuItemEntity item);
        Task UpdateMetadataAsync(string property, string description);
        Task DeleteMetadataAsync(string property);
        Task ClearAllEnrichmentAsync();
    }

    public class MenuService : IMenuService
    {
        private readonly TableClient _tableClient;
        private readonly DataSettings _dataSettings;
        private readonly ILogger<MenuService> _logger;

        public MenuService(TableServiceClient tableServiceClient, DataSettings dataSettings, ILogger<MenuService> logger)
        {
            _tableClient = tableServiceClient.GetTableClient("RestaurantMenu");
            _tableClient.CreateIfNotExists();
            _dataSettings = dataSettings;
            _logger = logger;
        }

        private string Slugify(string name)
        {
            if (string.IsNullOrEmpty(name)) return Guid.NewGuid().ToString();
            var sb = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c))
                    sb.Append(char.ToLowerInvariant(c));
                else if (c == ' ' || c == '-' || c == '_')
                    sb.Append('-');
            }
            string slug = sb.ToString().Replace("--", "-").Trim('-');
            return string.IsNullOrEmpty(slug) ? Guid.NewGuid().ToString() : slug;
        }

        public async Task SeedMenuAsync()
        {
            try
            {
                // 1. Seed Metadata definitions if empty
                var existingMetadata = await GetMetadataDefinitionsAsync();
                if (existingMetadata.Count == 0)
                {
                    _logger.LogInformation("Seeding default menu metadata definitions into Table Storage...");
                    var defaultMetadata = new Dictionary<string, string>
                    {
                        { "is_veg", "Filter for vegetarian/veg items only" },
                        { "is_non_veg", "Filter for non-vegetarian/non-veg items only" },
                        { "is_appetizer", "Filter for appetizers/starters (usually dry items)" },
                        { "is_curry", "Filter for curries/main courses (usually gravy items)" },
                        { "is_rice", "Filter for rice dishes (Biryanis, Fried Rice, Pulao)" },
                        { "is_bread", "Filter for bread items (Naan, Roti, Paratha)" },
                        { "is_soup", "Filter for soups" },
                        { "is_dessert", "Filter for desserts and cakes" },
                        { "is_drink", "Filter for beverages and drinks" },
                        { "is_dry", "Filter for dry prepared items (e.g., dry Manchurian, 65, tandoori starters)" },
                        { "is_gravy", "Filter for gravy/saucy prepared items (e.g., curries, gravy Manchurian)" }
                    };

                    foreach (var kvp in defaultMetadata)
                    {
                        await UpdateMetadataAsync(kvp.Key, kvp.Value);
                    }
                }

                // 2. Seed Menu Items from MinttMenu.json if empty
                var existingItems = await GetMenuAsync();
                if (existingItems.Count == 0)
                {
                    string menuPath = Path.Combine(_dataSettings.DataPath ?? "", "MinttMenu.json");
                    if (File.Exists(menuPath))
                    {
                        _logger.LogInformation("Seeding menu items from MinttMenu.json into Table Storage...");
                        string json = File.ReadAllText(menuPath);
                        var rawCategories = JsonSerializer.Deserialize<List<MenuCategory>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        if (rawCategories != null)
                        {
                            foreach (var cat in rawCategories)
                            {
                                foreach (var item in cat.Items)
                                {
                                    var entity = new MenuItemEntity
                                    {
                                        PartitionKey = "MENU",
                                        RowKey = Slugify(item.Name),
                                        Name = item.Name,
                                        Category = cat.Category,
                                        Price = item.Price,
                                        Description = item.Description,
                                        MetadataJson = "{}"
                                    };
                                    await _tableClient.AddEntityAsync(entity);
                                }
                            }
                        }
                    }
                    else
                    {
                        _logger.LogWarning("Seed file MinttMenu.json not found at {Path}. No items seeded.", menuPath);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred seeding menu items.");
            }
        }

        public async Task<List<MenuItemEntity>> GetMenuAsync()
        {
            var items = new List<MenuItemEntity>();
            try
            {
                var query = _tableClient.QueryAsync<MenuItemEntity>(filter: "PartitionKey eq 'MENU'");
                await foreach (var item in query)
                {
                    items.Add(item);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading menu from Table Storage.");
            }
            return items;
        }

        public async Task<Dictionary<string, string>> GetMetadataDefinitionsAsync()
        {
            var defs = new Dictionary<string, string>();
            try
            {
                var query = _tableClient.QueryAsync<MenuMetadataEntity>(filter: "PartitionKey eq 'METADATA'");
                await foreach (var def in query)
                {
                    defs[def.RowKey] = def.Description;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading metadata definitions from Table Storage.");
            }
            return defs;
        }

        public async Task UpdateMenuItemAsync(MenuItemEntity item)
        {
            item.PartitionKey = "MENU";
            if (string.IsNullOrEmpty(item.RowKey))
            {
                item.RowKey = Slugify(item.Name);
            }
            await _tableClient.UpsertEntityAsync(item);
        }

        public async Task UpdateMetadataAsync(string property, string description)
        {
            var entity = new MenuMetadataEntity
            {
                PartitionKey = "METADATA",
                RowKey = property.Trim().ToLowerInvariant(),
                Description = description
            };
            await _tableClient.UpsertEntityAsync(entity);
        }

        public async Task DeleteMetadataAsync(string property)
        {
            string cleanProp = property.Trim().ToLowerInvariant();
            await _tableClient.DeleteEntityAsync("METADATA", cleanProp);
        }

        public async Task ClearAllEnrichmentAsync()
        {
            var items = await GetMenuAsync();
            foreach (var item in items)
            {
                item.MetadataJson = "{}";
                await _tableClient.UpsertEntityAsync(item);
            }
        }
    }
}
