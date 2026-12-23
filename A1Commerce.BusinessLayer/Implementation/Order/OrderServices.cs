using A1Commerce.BusinessLayer.Helpers;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class OrderServices
    {
        private readonly I25DbContext _context;
        private readonly ICurrentUser _currentUser;
        private readonly IOrderStockService _stock;
        private readonly IStoreSettings _settings;

        public OrderServices(IRepository db, ICurrentUser currentUser, IOrderStockService stock, IStoreSettings settings)
        {
            _context = db.Context;
            _currentUser = currentUser;
            _stock = stock;
            _settings = settings;
        }

        public async Task<Order> CreateOrderAsync(OrderRequest request)
        {
            if (request.Channel is not OrderChannel channel)
                throw BusinessRuleException.ForField(nameof(OrderRequest.Channel), "Choose where the order came from.");

            if (request.PaymentMethod is not PaymentMethod paymentMethod)
                throw BusinessRuleException.ForField(nameof(OrderRequest.PaymentMethod), "Choose a payment method.");

            var isWebsite = channel == OrderChannel.Website;

            if (isWebsite && request.CustomerId == null)
                throw BusinessRuleException.ForField(nameof(OrderRequest.CustomerId), "A website order needs a customer.");

            int? userId = null;

            if (!isWebsite)
                userId = _currentUser.Id ?? throw new UnauthorizedException();

            var fee = await _context.ShippingMethods
                .Where(m => m.id == request.ShippingMethodId && m.IsActive)
                .Select(m => (decimal?)m.Fee)
                .FirstOrDefaultAsync();

            var order = new OrderRequest
            {
                CustomerId = request.CustomerId,
                Address = request.Address,
                ShippingMethodId = request.ShippingMethodId,
                ShippingCharge = fee ?? 0m,
                CouponCode = request.CouponCode,
                Channel = channel,
                PaymentMethod = paymentMethod,
                PaymentStatus = paymentMethod == PaymentMethod.CashOnDelivery ? PaymentStatus.Pending : PaymentStatus.Awaiting
            };

            if (!isWebsite)
            {
                order.ShippingCharge = request.ShippingCharge ?? order.ShippingCharge;
                order.DiscountType = request.DiscountType;
                order.DiscountValue = request.DiscountValue;
                order.OrderDate = request.OrderDate;
                order.Note = request.Note;
                order.PaymentStatus = request.PaymentStatus ?? order.PaymentStatus;
                order.PaymentReference = request.PaymentReference;
            }

            var orderLines = await ResolveVariantsAsync(request.Lines);
            var prepared = await PrepareOrderAsync(order, orderLines);
            var id = await RetryHelper.RetryOnConflictAsync(_context, () => SaveOrderAsync(prepared, order, userId));

            return await _context.Orders
                .AsNoTracking()
                .Include(o => o.Lines.OrderBy(l => l.id))
                .Include(o => o.Address)
                .Include(o => o.Payment)
                .FirstAsync(o => o.id == id);
        }

        private async Task<int> SaveOrderAsync(PreparedOrder prepared, OrderRequest request, int? userId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var now = DateTime.UtcNow;
            var number = await NextNumberAsync();
            var paid = request.PaymentStatus == PaymentStatus.Paid;
            var reference = TextHelper.Clean(request.PaymentReference);
            var address = request.Address;

            var taken = await _stock.TakeAsync(prepared.Lines);

            var order = new Order
            {
                Number = number,
                CustomerId = request.CustomerId,
                Channel = request.Channel!.Value,
                Status = OrderStatus.Confirmed,
                OrderDate = prepared.OrderDate,
                ShippingMethodId = request.ShippingMethodId,
                Subtotal = prepared.Subtotal,
                ShippingCharge = OrderMath.Round(request.ShippingCharge ?? 0m),
                CouponId = prepared.CouponId,
                CouponCode = prepared.CouponCode,
                DiscountType = prepared.CouponId == null ? request.DiscountType : null,
                DiscountValue = prepared.CouponId == null ? OrderMath.Round(request.DiscountValue) : 0m,
                DiscountAmount = prepared.Discount,
                GrossTotal = prepared.Gross,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                CreatedByUserId = userId,
                Address = new OrderAddress
                {
                    FirstName = address.FirstName.Trim(),
                    LastName = address.LastName.Trim(),
                    Email = TextHelper.Clean(address.Email),
                    Phone = address.Phone.Trim(),
                    Line1 = address.Line1.Trim(),
                    Line2 = TextHelper.Clean(address.Line2),
                    City = address.City.Trim(),
                    State = TextHelper.Clean(address.State),
                    PostalCode = TextHelper.Clean(address.PostalCode),
                    Country = address.Country.Trim()
                },
                Payment = new OrderPayment
                {
                    Method = request.PaymentMethod!.Value,
                    Status = request.PaymentStatus!.Value,
                    Amount = prepared.Gross,
                    Reference = reference,
                    PaidAt = paid ? now : null,
                    RecordedByUserId = paid ? userId : null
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

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            if (prepared.CouponId is int couponId)
                await UseCouponAsync(couponId, order, request.CustomerId);

            _stock.RecordSold(order, userId, taken);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return order.id;
        }

        private async Task UseCouponAsync(int couponId, Order order, int? customerId)
        {
            var coupon = await _context.Coupons.FirstAsync(c => c.id == couponId);

            if (coupon.UsageLimit > 0 && coupon.UsageCount >= coupon.UsageLimit)
                throw new ConflictException("This coupon has reached its usage limit.").WithKey("coupons.limit_reached");

            coupon.UsageCount++;

            _context.CouponUsages.Add(new CouponUsage
            {
                CouponId = couponId,
                OrderId = order.id,
                CustomerId = customerId,
                Code = order.CouponCode ?? coupon.Code,
                Amount = order.DiscountAmount
            });
        }

        private async Task<PreparedOrder> PrepareOrderAsync(OrderRequest request, List<OrderLineDto> orderLines)
        {
            var errors = new Dictionary<string, string[]>();

            if (request.CustomerId is int customerId && !await _context.Customers.AnyAsync(c => c.id == customerId && c.IsActive))
                errors[nameof(OrderRequest.CustomerId)] = new[] { "The customer does not exist or is inactive." };

            if (!await _context.ShippingMethods.AnyAsync(m => m.id == request.ShippingMethodId && m.IsActive))
                errors[nameof(OrderRequest.ShippingMethodId)] = new[] { "The shipping method does not exist or is inactive." };

            if (request.Channel != OrderChannel.Website && !(await _settings.GetAsync()).IsPaymentEnabled(request.PaymentMethod!.Value))
                errors[nameof(OrderRequest.PaymentMethod)] = new[] { "This payment method is turned off in Settings." };

            var merged = orderLines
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
                errors[nameof(OrderRequest.Lines)] = new[] { $"Product(s) not found or inactive: {string.Join(", ", unusable)}." };
            else if (await VariantRules.ErrorsAsync(_context, merged.Select(l => (l.ProductId, l.ProductAttributeId, l.ProductAttributeValueId))) is { } variantErrors)
                errors[nameof(OrderRequest.Lines)] = variantErrors;

            if (errors.Count > 0)
                throw new BusinessRuleException("The order refers to records that do not exist or cannot be used.", errors).WithKey("orders.invalid_references");

            var variants = await VariantNames.LoadAsync(_context, merged.Select(l => (l.ProductAttributeId, l.ProductAttributeValueId)));

            var lines = merged.Select(l =>
            {
                var product = products[l.ProductId];
                var price = OrderMath.Round(product.SalePrice ?? product.RegularPrice);

                return new PreparedOrderLine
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
            var shipping = OrderMath.Round(request.ShippingCharge ?? 0m);
            var discount = OrderMath.Discount(request.DiscountType, request.DiscountValue, subtotal);
            CouponResult? coupon = null;

            if (!string.IsNullOrWhiteSpace(request.CouponCode))
            {
                var message = request.DiscountType != null
                    ? "Use either a coupon or a discount, not both."
                    : (coupon = await CouponRules.EvaluateAsync(_context, request.CouponCode, request.CustomerId, lines.Select(l => new CouponLine(l.ProductId, l.LineTotal)).ToList())) is { Valid: false } bad ? bad.Message ?? "This coupon cannot be used." : null;

                if (message != null)
                    throw BusinessRuleException.ForField(nameof(OrderRequest.CouponCode), message);

                discount = coupon!.Discount;
            }

            var today = DateTime.UtcNow;
            var date = request.OrderDate?.Date ?? today.Date;

            return new PreparedOrder
            {
                Lines = lines,
                Subtotal = subtotal,
                Discount = discount,
                CouponId = coupon?.CouponId,
                CouponCode = coupon?.Code,
                Gross = OrderMath.Gross(subtotal, shipping, discount),
                OrderDate = date == today.Date ? today : date + today.TimeOfDay
            };
        }

        private async Task<List<OrderLineDto>> ResolveVariantsAsync(List<OrderLineDto> lines)
        {
            var productIds = lines.Select(l => l.ProductId).Distinct().ToList();
            var options = await _context.ProductAttributes
                .AsNoTracking()
                .Where(a => productIds.Contains(a.ProductId) && a.Values.Any())
                .Select(a => new { a.ProductId, a.DisplayOrder, a.id, ValueIds = a.Values.Select(v => v.id).ToList() })
                .ToListAsync();

            var errors = new List<string>();
            var resolved = new List<OrderLineDto>();

            foreach (var line in lines)
            {
                if (line.ValueIds == null || line.ValueIds.Count == 0)
                {
                    resolved.Add(line);
                    continue;
                }

                var own = options.Where(o => o.ProductId == line.ProductId).OrderBy(o => o.DisplayOrder).ThenBy(o => o.id).ToList();
                var chosen = line.ValueIds.Distinct().ToList();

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

                resolved.Add(new OrderLineDto
                {
                    ProductId = line.ProductId,
                    ProductAttributeId = Pick(0),
                    ProductAttributeValueId = Pick(1),
                    Quantity = line.Quantity
                });
            }

            if (errors.Count > 0)
            {
                throw new BusinessRuleException("The order refers to records that do not exist or cannot be used.", new Dictionary<string, string[]> { [nameof(OrderRequest.Lines)] = errors.ToArray() })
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
    }
}
