using A1Commerce.Core.Enums;

namespace A1Commerce.BusinessLayer.Implementation
{
    public static class OrderMath
    {
        public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        public static decimal LineTotal(int quantity, decimal unitPrice) => Round(quantity * unitPrice);

        public static decimal Discount(DiscountType? type, decimal value, decimal subtotal)
        {
            if (type == null || value <= 0 || subtotal <= 0)
                return 0m;

            var amount = type == DiscountType.Percent
                ? Round(subtotal * Math.Min(value, 100m) / 100m)
                : Round(value);

            return Math.Min(amount, subtotal);
        }

        public static decimal Gross(decimal subtotal, decimal shippingCharge, decimal discount) =>
            Round(subtotal + shippingCharge - discount);
    }
}
