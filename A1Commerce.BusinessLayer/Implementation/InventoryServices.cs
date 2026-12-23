using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class InventoryServices
    {
        private readonly I25DbContext _context;

        public InventoryServices(IRepository db)
        {
            _context = db.Context;
        }

        public async Task DeductStockAsync(Order order)
        {
            var stocks = await StockLocks.LoadAsync(_context, order.Lines.Select(l => l.ProductId));

            foreach (var line in order.Lines.OrderBy(l => l.ProductId).ThenBy(l => l.ProductAttributeId).ThenBy(l => l.ProductAttributeValueId))
            {
                if (!stocks.TryGetValue((line.ProductId, line.ProductAttributeId, line.ProductAttributeValueId), out var stock) || stock.QtyAvailable < line.Quantity)
                    throw OutOfStock(line, stock?.QtyAvailable ?? 0);

                stock.QtyAvailable -= line.Quantity;
                line.UnitCost = stock.Cost;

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
                    UserId = order.CreatedByUserId
                });
            }

            await _context.SaveChangesAsync();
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

        private static ConflictException OutOfStock(OrderItem line, int available)
        {
            var name = string.IsNullOrEmpty(line.VariantName) ? line.ProductName : line.ProductName + " (" + line.VariantName + ")";

            return (ConflictException)new ConflictException($"Not enough stock for {name}. Available: {available}.")
                .WithKey("orders.out_of_stock", new { product = name, available });
        }
    }
}
