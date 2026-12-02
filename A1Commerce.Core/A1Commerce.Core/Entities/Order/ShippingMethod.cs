namespace A1Commerce.Core.Entities
{
    public class ShippingMethod : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        public decimal Fee { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
