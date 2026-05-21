using Azure;
using Azure.Data.Tables;
using System;
using System.Collections.Generic;

namespace EcomBot.Api.Models
{
    public class TelegramMapping : ITableEntity
    {
        public string PartitionKey { get; set; } = "Mapping";
        public string RowKey { get; set; } = string.Empty; // Telegram User ID
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string CustomerId { get; set; } = string.Empty;
        public string Status { get; set; } = "Active"; // Active, Suspended, etc.
    }
}
