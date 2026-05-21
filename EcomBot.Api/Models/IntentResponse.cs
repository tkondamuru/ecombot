using System.Collections.Generic;

namespace EcomBot.Api.Models
{
    public class IntentResponse
    {
        public string Operation { get; set; } = "unknown";
        public double Confidence { get; set; }
        public IntentParameters Parameters { get; set; } = new();
        public List<string> MissingFields { get; set; } = [];
        public bool NeedsClarification { get; set; }
        public string UserMessage { get; set; } = string.Empty;
    }

    public class IntentParameters
    {
        public string? PartSearchKey { get; set; }
        public string? PartType { get; set; } // A or S
        public string? Make { get; set; }
        public string? Model { get; set; }
        public int? Year { get; set; }
        public string? GlassType { get; set; }
        public int? ShipToNo { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? DeliveryType { get; set; }
        public string? Date { get; set; }
        public string? TimeWindow { get; set; }
        public string? Branch { get; set; }
        public int? Quantity { get; set; }
        public string? Vin { get; set; }
        public string? Barcode { get; set; }
    }
}
