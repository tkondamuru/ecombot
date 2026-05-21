using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PGW.AutoGlass.CSR.Infrastructure.DataTransferObjects
{
    public class StockDto
    {
        public string PartSearchKey { get; set; } = string.Empty;
        public string PartType { get; set; } = string.Empty;
        public int ShipToNo { get; set; }
        public string Identifier { get; set; } = string.Empty;

        public string PartDesc { get; set; } = string.Empty;
        public string PartNo { get; set; } = string.Empty;
        public int CategoryCode { get; set; }
        public string ColorCode { get; set; } = string.Empty;
        public string MfgCode { get; set; } = string.Empty;
        public string HardwareInd { get; set; } = string.Empty;
        public int ItemUIDNo { get; set; }
        public string AlternatePartCode { get; set; } = string.Empty;
        public string TypeIndicator { get; set; } = string.Empty;
        public int OnHandQty { get; set; }
        public string RelPartIndicator { get; set; } = string.Empty;
        public decimal ListPrice { get; set; }
        public decimal SellingPrice { get; set; }
        public string PriceMethodDesc { get; set; } = string.Empty;
        public DateTime? ShipDate { get; set; }
        public DateTime DeliveryDate { get; set; }
        public decimal ThresholdPrice { get; set; }
        public decimal StdCost { get; set; }
        public string PartNoteIndicator { get; set; } = string.Empty;
        public int InTransitQty { get; set; }
        public decimal NAGSPrice { get; set; }
        public string Extended_NAGSPrice { get; set; } = string.Empty;
        public int NAGSHours { get; set; }
        public string Partflag { get; set; } = string.Empty;
        public string Sundry_Partflag { get; set; } = string.Empty;
        public string Extended_Partflag { get; set; } = string.Empty;
        public bool IsProfitCenterStock { get; set; }
        public bool IsTransferSearchPart { get; set; }
        public bool IsQuickResponse { get; set; }
        public bool IsExtendedSearchPart { get; set; }
        public bool IsAdvancedAdd { get; set; }
        public bool IsBuyout { get; set; }
        public bool IsDeductable { get; set; }
        public string ItemPONumber { get; set; } = string.Empty;
        //these can be transfer or customer
        public int TransferLocNo { get; set; }
        public string TransferLocName { get; set; } = string.Empty;
        public DateTime TransferEstDeliveryDate { get; set; }
        public int TransferRouteId { get; set; }
        public string TransferRouteDesc { get; set; } = string.Empty;
        public DateTime? TransferDepartDate { get; set; }

        //these are always w.r.t customer
        public int CustomerRouteId { get; set; }
        public string CustomerRouteName { get; set; } = string.Empty;
        public int CustomerLocNo { get; set; }
        public string CustomerLocName { get; set; } = string.Empty;
        public DateTime CustomerDepatureDate { get; set; }
        public DateTime CustomerEstDeliveryDate { get; set; }

        public string Address1 { get; set; } = string.Empty;
        public string Address2 { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string ZipCode { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string RouteInfo { get; set; } = string.Empty;
        public string DeliveryMethodName { get; set; } = string.Empty;
        public int DeliveryMethodCode { get; set; }

        //sudry part additional
        public int StdShipQuantity { get; set; }
        public string VendorPartNumber { get; set; } = string.Empty;
        public decimal OverRidePrice { get; set; }
        public string OverRideReason { get; set; } = string.Empty;
        public string OverrideComment { get; set; } = string.Empty;
        public string PrintItemPriceInd { get; set; } = "Y";
        public string PrintShipperPriceInd { get; set; } = "Y";
        public DateTime LocalDateTime { get; set; }
        public DateTime UTCDateTime { get; set; }
        public string GroupId { get; set; } = string.Empty;
        public string GroupText { get;set; } = string.Empty;
        public string Status { get;set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty; 
        public bool IsReleased { get;set; }
        public bool UpdateGroup { get;set; }
        public string AbnormalSaleFlag { get; set; } = "N";
        public decimal UnitFreight { get; set; }
        public decimal MaxFreight { get; set; }
        public decimal Freight => Math.Min(CartCount * UnitFreight, MaxFreight);
        public string ItemComment { get; set; } = string.Empty;
        public string SplProcCd { get; set; } = string.Empty;
        public string DealerCode { get; set; } = string.Empty;
        public string? SupplierDelMthd { get; set; }
        public int SupplierUIDNo { get; set; }
        public string BuyoutOverrideInd { get; set; } = String.Empty;
        public decimal RequisitionNumber { get; set; }
        public decimal PurchasePrice { get; set; }
        public int? DeductibleShipToNo { get; set; }
        public string? DeductibleShipToName { get; set; }
        public string OverrideMode { get; set; } = "Cart";
        public int OverridePriceUID { get; set; } = 0;
        public int CartCount { get; set; }
        public decimal SearchSequenceNo { get; set; }

        // PO# fields stored at item level
        public string OrderPO { get; set; } = string.Empty;
        public string LinePO { get; set; } = string.Empty;

        public void UpdateCartCount(int value)
        {
            CartCount = value;
        }

        public void IncrementCartCount(int value)
        {
            CartCount += value;
        }
        public string? Parent { get; set; }
        public bool IsCalibrationPart { get; set; }

        public StockDto ShallowCopy()
        {
            return (StockDto)this.MemberwiseClone();
        }
    }
}
