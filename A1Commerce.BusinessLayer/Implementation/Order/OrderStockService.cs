using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class OrderStockService : IOrderStockService
    {
        private readonly I25DbContext _context;

        public OrderStockService(IRepository db)
        {
            _context = db.Context;
        }

        public async Task<List<StockTaken>> TakeAsync(IEnumerable<PreparedOrderLine> lines)
        {
            var ordered = lines.OrderBy(l => l.ProductId).ThenBy(l => l.ProductAttributeId).ThenBy(l => l.ProductAttributeValueId).ToList();
            var stocks = await StockLocks.LoadAsync(_context, ordered.Select(l => l.ProductId));
            var taken = new List<StockTaken>();

            foreach (var line in ordered)
            {
                if (!stocks.TryGetValue((line.ProductId, line.ProductAttributeId, line.ProductAttributeValueId), out var stock) || stock.QtyAvailable < line.Quantity)
                    throw OutOfStock(line, stock?.QtyAvailable ?? 0);

                stock.QtyAvailable -= line.Quantity;
                taken.Add(new StockTaken(line, stock));
            }

            return taken;
        }

        public void RecordSold(Order order, int? userId, IEnumerable<StockTaken> taken)
        {
            foreach (var (line, stock) in taken)
            {
                _context.StockMovements.Add(new StockMovement
                {
                    ProductId = line.ProductId,
                    ProductAttributeId = line.ProductAttributeId,
                    ProductAttributeValueId = line.ProductAttributeValueId,
                    Reason = StockMovementReason.Sold,
                    AvailableChange = -line.Quantity,
                    AvailableAfter = stock.QtyAvailable,
                    DamagedAfter = stock.QtyDamaged,
                    OrderId = order.id,
                    Note = order.Number,
                    UserId = userId
                });
            }
        }

        public async Task RestockAsync(Order order, string? cancelNote, int? userId)
        {
            var stocks = await StockLocks.LoadAsync(_context, order.Lines.Select(l => l.ProductId));
            var note = cancelNote == null ? "Cancelled " + order.Number : "Cancelled " + order.Number + ": " + cancelNote;

            foreach (var line in order.Lines.OrderBy(l => l.ProductId).ThenBy(l => l.ProductAttributeId).ThenBy(l => l.ProductAttributeValueId))
            {
                var key = (line.ProductId, line.ProductAttributeId, line.ProductAttributeValueId);

                if (!stocks.TryGetValue(key, out var stock))
                {
                    stock = new ProductStock { ProductId = line.ProductId, ProductAttributeId = line.ProductAttributeId, ProductAttributeValueId = line.ProductAttributeValueId };
                    _context.ProductStocks.Add(stock);
                    stocks[key] = stock;
                }

                stock.QtyAvailable += line.Quantity;

                _context.StockMovements.Add(new StockMovement
                {
                    ProductId = line.ProductId,
                    ProductAttributeId = line.ProductAttributeId,
                    ProductAttributeValueId = line.ProductAttributeValueId,
                    Reason = StockMovementReason.Restocked,
                    AvailableChange = line.Quantity,
                    AvailableAfter = stock.QtyAvailable,
                    DamagedAfter = stock.QtyDamaged,
                    OrderId = order.id,
                    Note = note.Length > 500 ? note[..500] : note,
                    UserId = userId
                });
            }
        }

        private static ConflictException OutOfStock(PreparedOrderLine line, int available)
        {
            var name = string.IsNullOrEmpty(line.VariantName) ? line.ProductName : line.ProductName + " (" + line.VariantName + ")";

            return (ConflictException)new ConflictException($"Not enough stock for {name}. Available: {available}.")
                .WithKey("orders.out_of_stock", new { product = name, available });
        }
    }
}
