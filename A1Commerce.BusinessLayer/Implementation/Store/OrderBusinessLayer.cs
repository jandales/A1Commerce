using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation.Store
{
    public class OrderBusinessLayer : Implementation.OrderBusinessLayer
    {
        private const int Deadlock = 1205;
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        private const int MaxAttempts = 3;

        private readonly IOrderStockService _stock;

        public OrderBusinessLayer(IRepository db, ICurrentUser currentUser, IOrderStockService stock, IStoreSettings settings)
            : base(db, currentUser, stock, settings)
        {
            _stock = stock;
        }

        public async Task<Order> CreateOrderAsync(WebsiteOrderRequest request)
        {
            var fee = await _context.ShippingMethods
                .Where(m => m.id == request.ShippingMethodId && m.IsActive)
                .Select(m => (decimal?)m.Fee)
                .FirstOrDefaultAsync();

            var order = new ManualOrderRequest
            {
                CustomerId = request.CustomerId,
                Address = request.Address,
                Lines = await ResolveVariantsAsync(request.Lines),
                ShippingMethodId = request.ShippingMethodId,
                ShippingCharge = fee ?? 0m,
                CouponCode = request.CouponCode,
                Channel = OrderChannel.Website,
                Payment = new ManualOrderPaymentDto
                {
                    Method = request.PaymentMethod,
                    Status = request.PaymentMethod == PaymentMethod.CashOnDelivery ? PaymentStatus.Pending : PaymentStatus.Awaiting
                }
            };

            var plan = await PlanAsync(order);
            var id = await RunAsync(() => SaveOrderAsync(plan, order));

            return (await GetByIdAsync(id))!;
        }

        public async Task<CouponCheckResult> CheckCouponAsync(int customerId, string? code, List<WebsiteOrderLineDto> lines)
        {
            var quantities = lines
                .GroupBy(l => l.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

            var ids = quantities.Keys.ToList();
            var prices = await _context.Products
                .AsNoTracking()
                .Where(p => ids.Contains(p.id) && p.IsActive)
                .Select(p => new { p.id, p.RegularPrice, p.SalePrice })
                .ToListAsync();

            var couponLines = prices
                .Select(p => new CouponLine(p.id, OrderMath.LineTotal(quantities[p.id], OrderMath.Round(p.SalePrice ?? p.RegularPrice))))
                .ToList();

            var result = await CouponRules.EvaluateAsync(_context, code, customerId, couponLines);

            return new CouponCheckResult
            {
                Valid = result.Valid,
                Message = result.Message,
                Discount = result.Discount,
                Code = result.Valid ? result.Code : null
            };
        }

        public async Task SetPaymentReferenceAsync(int id, string reference)
        {
            await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Reference, reference)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));
        }

        public async Task<bool> RecordOnlinePaymentAsync(int id, string reference)
        {
            var now = DateTime.UtcNow;

            var claimed = await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting && p.Order!.Status != OrderStatus.Cancelled)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.Reference, reference)
                    .SetProperty(p => p.PaidAt, (DateTime?)now)
                    .SetProperty(p => p.RecordedByUserId, (int?)null)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

            return claimed > 0;
        }

        public async Task<bool> CancelUnpaidAsync(int id, string note)
        {
            var cancelled = await RunAsync(async () =>
            {
                return await CancelUnpaidOrderAsync(id, note) ? 1 : 0;
            });

            return cancelled == 1;
        }

        private async Task<int> SaveOrderAsync(OrderPlan plan, ManualOrderRequest request)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var number = await NextNumberAsync();
            var address = request.Address;

            var taken = await _stock.TakeAsync(plan.Lines);

            var order = new Order
            {
                Number = number,
                CustomerId = request.CustomerId,
                Channel = request.Channel,
                Status = OrderStatus.Confirmed,
                OrderDate = plan.OrderDate,
                ShippingMethodId = request.ShippingMethodId,
                Subtotal = plan.Subtotal,
                ShippingCharge = OrderMath.Round(request.ShippingCharge),
                CouponId = plan.CouponId,
                CouponCode = plan.CouponCode,
                DiscountType = plan.CouponId == null ? request.DiscountType : null,
                DiscountValue = plan.CouponId == null ? OrderMath.Round(request.DiscountValue) : 0m,
                DiscountAmount = plan.Discount,
                GrossTotal = plan.Gross,
                CreatedByUserId = null,
                Address = new OrderAddress
                {
                    FirstName = address.FirstName.Trim(),
                    LastName = address.LastName.Trim(),
                    Email = Clean(address.Email),
                    Phone = address.Phone.Trim(),
                    Line1 = address.Line1.Trim(),
                    Line2 = Clean(address.Line2),
                    City = address.City.Trim(),
                    State = Clean(address.State),
                    PostalCode = Clean(address.PostalCode),
                    Country = address.Country.Trim()
                },
                Payment = new OrderPayment
                {
                    Method = request.Payment.Method,
                    Status = request.Payment.Status,
                    Amount = plan.Gross
                }
            };

            foreach (var (line, stock) in taken)
            {
                order.Lines.Add(new OrderItem
                {
                    ProductId = line.ProductId,
                    ProductAttributeId = line.ProductAttributeId,
                    ProductAttributeValueId = line.ProductAttributeValueId,
                    ProductName = line.ProductName,
                    VariantName = line.VariantName,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    LineTotal = line.LineTotal,
                    UnitCost = stock.Cost
                });
            }

            _dbSet.Add(order);
            await _context.SaveChangesAsync();

            if (plan.CouponId is int couponId)
                await UseCouponAsync(couponId, order, request.CustomerId);

            _stock.RecordSold(order, null, taken);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return order.id;
        }

        private async Task<bool> CancelUnpaidOrderAsync(int id, string? note)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var now = DateTime.UtcNow;

            var locked = await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

            if (locked == 0)
                return false;

            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == OrderStatus.Confirmed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.CancelledAt, (DateTime?)now)
                    .SetProperty(o => o.CancelledByUserId, (int?)null)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
                return false;

            var order = await _dbSet.Include(o => o.Lines).FirstAsync(o => o.id == id);
            var cancelNote = Clean(note);

            if (cancelNote != null)
                order.Note = string.IsNullOrEmpty(order.Note) ? "Cancelled: " + cancelNote : order.Note + "\nCancelled: " + cancelNote;

            await GiveCouponBackAsync(order);

            await _stock.RestockAsync(order, cancelNote, null);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return true;
        }

        private async Task<OrderPlan> PlanAsync(ManualOrderRequest request)
        {
            var errors = new Dictionary<string, string[]>();

            if (request.CustomerId is int customerId && !await _context.Customers.AnyAsync(c => c.id == customerId && c.IsActive))
                errors[nameof(ManualOrderRequest.CustomerId)] = new[] { "The customer does not exist or is inactive." };

            if (!await _context.ShippingMethods.AnyAsync(m => m.id == request.ShippingMethodId && m.IsActive))
                errors[nameof(ManualOrderRequest.ShippingMethodId)] = new[] { "The shipping method does not exist or is inactive." };

            var merged = request.Lines
                .GroupBy(l => (l.ProductId, l.ProductAttributeId, l.ProductAttributeValueId))
                .Select(g => (g.Key.ProductId, g.Key.ProductAttributeId, g.Key.ProductAttributeValueId, Quantity: g.Sum(l => l.Quantity)))
                .ToList();

            var productIds = merged.Select(l => l.ProductId).Distinct().ToList();
            var products = await _context.Products
                .AsNoTracking()
                .Where(p => productIds.Contains(p.id))
                .Select(p => new { p.id, p.Name, p.RegularPrice, p.SalePrice, p.IsActive })
                .ToDictionaryAsync(p => p.id);

            var unusable = productIds.Where(id => !products.TryGetValue(id, out var p) || !p.IsActive).ToList();

            if (unusable.Count > 0)
                errors[nameof(ManualOrderRequest.Lines)] = new[] { $"Product(s) not found or inactive: {string.Join(", ", unusable)}." };
            else if (await VariantRules.ErrorsAsync(_context, merged.Select(l => (l.ProductId, l.ProductAttributeId, l.ProductAttributeValueId))) is { } variantErrors)
                errors[nameof(ManualOrderRequest.Lines)] = variantErrors;

            if (errors.Count > 0)
                throw new BusinessRuleException("The order refers to records that do not exist or cannot be used.", errors).WithKey("orders.invalid_references");

            var variants = await VariantNames.LoadAsync(_context, merged.Select(l => (l.ProductAttributeId, l.ProductAttributeValueId)));

            var lines = merged.Select(l =>
            {
                var product = products[l.ProductId];
                var price = OrderMath.Round(product.SalePrice ?? product.RegularPrice);

                return new OrderPlanLine
                {
                    ProductId = l.ProductId,
                    ProductAttributeId = l.ProductAttributeId,
                    ProductAttributeValueId = l.ProductAttributeValueId,
                    ProductName = product.Name,
                    VariantName = variants.GetValueOrDefault((l.ProductAttributeId, l.ProductAttributeValueId)),
                    Quantity = l.Quantity,
                    UnitPrice = price,
                    LineTotal = OrderMath.LineTotal(l.Quantity, price)
                };
            }).ToList();

            var subtotal = lines.Sum(l => l.LineTotal);
            var shipping = OrderMath.Round(request.ShippingCharge);
            var discount = OrderMath.Discount(request.DiscountType, request.DiscountValue, subtotal);
            CouponResult? coupon = null;

            if (!string.IsNullOrWhiteSpace(request.CouponCode))
            {
                coupon = await CouponRules.EvaluateAsync(_context, request.CouponCode, request.CustomerId, lines.Select(l => new CouponLine(l.ProductId, l.LineTotal)).ToList());

                if (!coupon.Valid)
                    throw BusinessRuleException.ForField(nameof(ManualOrderRequest.CouponCode), coupon.Message ?? "This coupon cannot be used.");

                discount = coupon.Discount;
            }

            return new OrderPlan
            {
                Lines = lines,
                Subtotal = subtotal,
                Discount = discount,
                CouponId = coupon?.CouponId,
                CouponCode = coupon?.Code,
                Gross = OrderMath.Gross(subtotal, shipping, discount),
                OrderDate = DateTime.UtcNow
            };
        }

        private async Task<List<ManualOrderLineDto>> ResolveVariantsAsync(List<WebsiteOrderLineDto> lines)
        {
            var productIds = lines.Select(l => l.ProductId).Distinct().ToList();
            var options = await _context.ProductAttributes
                .AsNoTracking()
                .Where(a => productIds.Contains(a.ProductId) && a.Values.Any())
                .Select(a => new { a.ProductId, a.DisplayOrder, a.id, ValueIds = a.Values.Select(v => v.id).ToList() })
                .ToListAsync();

            var errors = new List<string>();
            var resolved = new List<ManualOrderLineDto>();

            foreach (var line in lines)
            {
                var own = options.Where(o => o.ProductId == line.ProductId).OrderBy(o => o.DisplayOrder).ThenBy(o => o.id).ToList();
                var chosen = (line.ValueIds ?? new List<int>()).Distinct().ToList();

                if (chosen.Any(v => !own.Any(o => o.ValueIds.Contains(v))) || own.Any(o => chosen.Count(o.ValueIds.Contains) > 1))
                {
                    errors.Add($"Product {line.ProductId}: the chosen options do not match this product.");
                    continue;
                }

                int? Pick(int index)
                {
                    if (index >= own.Count)
                        return null;

                    return chosen.Where(own[index].ValueIds.Contains).Select(v => (int?)v).FirstOrDefault();
                }

                resolved.Add(new ManualOrderLineDto
                {
                    ProductId = line.ProductId,
                    ProductAttributeId = Pick(0),
                    ProductAttributeValueId = Pick(1),
                    Quantity = line.Quantity
                });
            }

            if (errors.Count > 0)
            {
                throw new BusinessRuleException("The order refers to records that do not exist or cannot be used.", new Dictionary<string, string[]> { [nameof(WebsiteOrderRequest.Lines)] = errors.ToArray() })
                    .WithKey("orders.invalid_references");
            }

            return resolved;
        }

        private async Task<string> NextNumberAsync()
        {
            var values = await _context.Database
                .SqlQueryRaw<long>($"SELECT NEXT VALUE FOR [{I25DbContext.OrderNumberSequence}] AS [Value]")
                .ToListAsync();

            return $"ORD-{values[0]:D6}";
        }

        private async Task<int> RunAsync(Func<Task<int>> action)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return await action();
                }
                catch (Exception ex) when (attempt < MaxAttempts && IsRetryable(ex))
                {
                    _context.ChangeTracker.Clear();
                }
            }
        }

        private static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static bool IsRetryable(Exception ex)
        {
            switch (ex)
            {
                case DbUpdateConcurrencyException:
                    return true;
                case DbUpdateException { InnerException: SqlException sql }:
                    return IsRetryableSql(sql);
                case SqlException sql:
                    return IsRetryableSql(sql);
                default:
                    return false;
            }
        }

        private static bool IsRetryableSql(SqlException sql)
        {
            return sql.Number is Deadlock or UniqueIndexViolation or UniqueConstraintViolation;
        }
    }
}
