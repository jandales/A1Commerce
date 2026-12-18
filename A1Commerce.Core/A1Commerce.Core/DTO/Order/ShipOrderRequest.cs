namespace A1Commerce.Core.DTO
{
    public class ShipOrderRequest
    {
        /// <summary>Who delivers the order. Optional; must be an active courier when given.</summary>
        public int? CourierId { get; set; }

        public string? TrackingNumber { get; set; }
    }
}
