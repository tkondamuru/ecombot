using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PGW.AutoGlass.CSR.Infrastructure.DataTransferObjects
{
    public class OrderActivityDto
    {
        public DateTime DepartureDateTime { get; set; }
        public int shipToNo { get; set; }
        public string? RouteDescription { get; set; } = string.Empty;
        public string? CustomerPONumber { get; set; } = string.Empty;
        public string? PartDescription { get; set; } = string.Empty;
        public int ShipQuantity { get; set; }
        public string? OrderStatusCode { get; set; } = string.Empty;
        public string? OrderType { get; set; } = string.Empty;
        public string? ItemCommentIndicator { get; set; }
        public string? ItemCommentText { get; set; } = string.Empty;
        public int ShipperNumber { get; set; }
        public int LocationNumber { get; set; }
        public int ItemUIDNumber { get; set; }
        public string? OrderSourceCode { get; set; } = string.Empty;
        public string? ShipperCommentIndicator { get; set; }
        public string? ShipperCommentText { get; set; } = string.Empty;
        public string? CustomerItemPONumber { get; set; } = string.Empty;
        public string? ItemPONumber { get; set; } = string.Empty;
        public string? BuyoutIndicator { get; set; }
        public string? TransferIndicator { get; set; }
        public DateTime? TransferReceiptDateTime { get; set; }
        public string? ItemStatusCode { get; set; } = string.Empty;
        public int DeliveryMethodCode { get; set; }
        public string? DeliveryMethodDesc { get; set; } = string.Empty;
        public string? CallerName { get; set; } = string.Empty;
        public string? PPGReferenceNumber { get; set; } = string.Empty;
        public string? ChilliIndicator { get; set; }
        public int TransferLocationNumber { get; set; }
        public int TransferShipperNumber { get; set; }
        public string? TransferCommentText { get; set; } = string.Empty;
        public string? LumpSumInvoice { get; set; } = string.Empty;
        public string? LumpSumShip { get; set; } = string.Empty;       
        public decimal UnitPrice { get; set; }
        public string? OrderTakenBy { get; set; } = string.Empty;
        public string? TransferLocationName { get; set; } = string.Empty;
        public decimal ShipperPrice { get; set; }
        public string? SupplierName { get; set; } = string.Empty;
        public string CommInd { get; set; }

        public string RecordIndicator { get; set; }
        public bool IsPopup { get; set; }
        public decimal RequestedPrice {  get; set; }
        public decimal StandardCost { get; set; }
        public string OverrideComment { get; set; }
        //public OverrideDataDTO OverrideData { get; set; } = new OverrideDataDTO();
        public decimal ApprovedPrice;
    }
}
