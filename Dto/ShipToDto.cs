namespace PGW.AutoGlass.CSR.Infrastructure.DataTransferObjects
{
    public class ShipToDto
    {
        public int ShipToNo { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string Address1 { get; set; } = string.Empty;
        public string Address2 { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string ZipCode { get; set; } = string.Empty;
        public string WebUserTypeCD { get; set; } =string.Empty;
        public string DeadBeatIndicator { get; set; } = string.Empty;
        public string OrderPoPrefixText { get; set; } = string.Empty;
        public string OrderPoIndicator { get; set; } = string.Empty;
        public string ItemPoIndicator { get; set; } = string.Empty;
        public int CustomerDeliveryMethod { get; set; }
        public int ARNumber { get; set; }
        public string QuotesPinInd { get; set; } = string.Empty;
        public string PinNo { get; set; } = string.Empty;
        public string OrderPinInd { get; set; } = string.Empty;
        public string OrderPinNo { get; set; } = string.Empty;
        public string QuotesInd { get; set; } = string.Empty;
        public string NAGSPriceInd { get; set; } = string.Empty;   
        public string PhoneNumber { get; set; } = string.Empty;
        public string StoreNumber { get; set; } = string.Empty;
        public string DealerCode { get; set; } = string.Empty;
        public string MarketManagerName { get; set; } = string.Empty;
        public string MarketManagerPhoneNumber { get; set; } = string.Empty;
        public string SalesRepName { get; set; } = string.Empty;
        public string SalesRepPhoneNumber { get; set; } = string.Empty;
        public string CreditManagerName { get; set; } = string.Empty;
        public string CreditManagaerPhoneNumber { get; set; } = string.Empty;
        public string HlfCd { get; set; } = string.Empty;
        public string SplProcCd { get; set; } = string.Empty;
        public string? CustomerComment { get; set; }
        public string CodInd { get; set; } = string.Empty;
        public string ExportInd { get; set; } = string.Empty;

        public ARPoValidationDto OrderPoValidation { get; set; } = new();
        public ARPoValidationDto ItemPoValidation { get; set; } = new();
    }
}
