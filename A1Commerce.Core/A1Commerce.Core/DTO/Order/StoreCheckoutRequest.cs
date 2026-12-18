namespace A1Commerce.Core.DTO
{
    public class StoreCheckoutRequest
    {
        public OrderAddressDto Address { get; set; } = new();
        public int ShippingMethodId { get; set; }
        public List<WebsiteOrderLineDto> Lines { get; set; } = new();
    }
}
