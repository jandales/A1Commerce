using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IOrderStockService
    {
        Task<List<StockTaken>> TakeAsync(IEnumerable<PreparedOrderLine> lines);

        void RecordSold(Order order, int? userId, IEnumerable<StockTaken> taken);

        Task RestockAsync(Order order, string? cancelNote, int? userId);
    }
}
