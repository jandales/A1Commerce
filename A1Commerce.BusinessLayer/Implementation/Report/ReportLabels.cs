using A1Commerce.Core.Enums;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal static class ReportLabels
    {
        public static string Payment(PaymentMethod method) => method switch
        {
            PaymentMethod.CashOnDelivery => "Cash on delivery",
            PaymentMethod.Cash => "Cash",
            PaymentMethod.BankTransfer => "Bank transfer",
            PaymentMethod.GCash => "GCash",
            PaymentMethod.Maya => "Maya",
            _ => "Other"
        };

        public static string Channel(OrderChannel channel) => channel switch
        {
            OrderChannel.Website => "Website",
            OrderChannel.Facebook => "Facebook",
            OrderChannel.Instagram => "Instagram",
            OrderChannel.TikTok => "TikTok",
            OrderChannel.Phone => "Phone",
            OrderChannel.WalkIn => "Walk-in",
            _ => "Other"
        };

        public static string Reason(StockMovementReason reason) => reason switch
        {
            StockMovementReason.Received => "Received",
            StockMovementReason.Unposted => "Unposted",
            StockMovementReason.Sold => "Sold",
            StockMovementReason.Restocked => "Restocked",
            _ => reason.ToString()
        };
    }
}
