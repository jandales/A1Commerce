namespace A1Commerce.Core.DTO
{
    public class CodDueDto
    {
        public CountAmountDto Shipped { get; set; } = new();
        public CountAmountDto NotShipped { get; set; } = new();
    }
}
