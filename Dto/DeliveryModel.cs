using PGW.AutoGlass.CSR.Infrastructure.DataTransferObjects;

namespace PGW.AutoGlass.CSR.Infrastructure.ModelObjects
{
    public  class DeliveryModel
    {
        public ShipToDto Customer { get; set; } = new();
        public Delivery Delivery { get; set; } = new();
    }

    public class Delivery
    {
        public DefaulDeliveryModel defaults { get; set; } = new();
        public List<BranchModel> servbranches { get; set; } = [];
        public List<RouteModel> routes { get; set; } = [];
        public Dictionary<int, List<WillCallTimesDto>> willcalldates { get; set; } = [];
        public List<Tuple<int, string>> delvmethods { get; set; } = new();
    }

    public class BranchModel
    {
        public int loc_no { get; set; }
        public string loc_nm { get; set; } = string.Empty;
        public string primary { get; set; } = string.Empty;
        public string truck { get; set; } = string.Empty;
        public string willcall { get; set; } = string.Empty;
        public string buyout { get; set; } = string.Empty;
        public string cc { get; set; } = string.Empty;
        public bool drop_shipment { get; set; }
        public bool non_scheduled_delivery { get; set; }
        public string LineItemRePriceIndicator { get; set; } = string.Empty;
        public string FreightInd { get; set; } = string.Empty;
        public List<Tuple<int, string>> delvmethods { get; set; } = new();
    }
    public class RouteModel
    {
        public int route_id { get; set; }
        public string route_name { get; set; } = string.Empty;
        public string branch { get; set; } = string.Empty;
        public string date { get; set; } = string.Empty;
        public string route_datetime { get; set; } = string.Empty;
    }

    public class DefaulDeliveryModel
    {
        public int delivery_method { get; set; }
        public int loc_no { get; set; }
        public int route_id { get; set; }
        public string? date { get; set; } = string.Empty;
        public string timeonly { get; set; } = string.Empty;
        public string address1 { get; set; } = string.Empty;
        public string address2 { get; set; } = string.Empty;
        public string city { get; set; } = string.Empty;
        public string state { get; set; } = string.Empty;
        public string zip { get; set; } = string.Empty;
    }
}
