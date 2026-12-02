using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public sealed record StockTaken(OrderPlanLine Line, ProductStock Stock);
}
