using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class OrderBusinessLayer : BaseBusinessLayer<Order>, IOrderBusinessLayer
    {
        private const int Deadlock = 1205;
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        private const int MaxAttempts = 3;

        private readonly ICurrentUser _currentUser;
        private readonly IOrderStockService _stock;
        private readonly IStoreSettings _settings;

        public OrderBusinessLayer(IRepository db, ICurrentUser currentUser, IOrderStockService stock, IStoreSettings settings) : base(db)
        {
            _currentUser = currentUser;
            _stock = stock;
            _settings = settings;
        }

        public override Task AddAsync(Order entity) => throw ManualOnly();

        public override Task UpdateSync(Order entity) => throw ManualOnly();

        public override Task DeleteAsync(Order entity) => throw ManualOnly();

        public override async Task<Order?> GetByIdAsync(int id)
        {
            var order = await _dbSet
                .AsNoTracking()
                .Include(o => o.Lines.OrderBy(l => l.id))
                .Include(o => o.Address)
                .Include(o => o.Payment)
                .Include(o => o.Courier)
                .FirstOrDefaultAsync(o => o.id == id);

            if (order == null)
                return null;

            order.CreatedByName = await _context.Users
                .Where(u => u.id == order.CreatedByUserId)
                .Select(u => u.Name)
                .FirstOrDefaultAsync();

            return order;
        }

        protected override IQueryable<Order> ListQuery() => _dbSet.AsNoTracking().Include(o => o.Address).Include(o => o.Payment);

        public async Task<Order> CreateManualAsync(ManualOrderRequest request)
        {
            var userId = _currentUser.Id!.Value;
            var plan = await PlanAsync(request);

            var id = await RunAsync(() => SaveOrder(plan, request, userId));

            return (await GetByIdAsync(id))!;
        }

        public async Task<Order> MarkPaidAsync(int id, MarkOrderPaidRequest request)
        {
            var userId = _currentUser.Id!.Value;
            var now = DateTime.UtcNow;
            var reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();

            if (!(await _settings.GetAsync()).IsPaymentEnabled(request.Method))
                throw PaymentMethodOff(nameof(MarkOrderPaidRequest.Method));

            var claimed = await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting && p.Order!.Status != OrderStatus.Cancelled)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.Method, request.Method)
                    .SetProperty(p => p.Reference, reference)
                    .SetProperty(p => p.PaidAt, (DateTime?)now)
                    .SetProperty(p => p.RecordedByUserId, (int?)userId)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException("This order is not waiting for payment.").WithKey("orders.not_awaiting_payment")
                    : NotFoundException.ForEntity(nameof(Order));
            }

            return (await GetByIdAsync(id))!;
        }

        public async Task<Order> ShipAsync(int id, ShipOrderRequest? request = null)
        {
            var courierId = request?.CourierId;
            var tracking = Clean(request?.TrackingNumber);

            if (courierId is int cid && !await _context.Couriers.AnyAsync(c => c.id == cid && c.IsActive))
            {
                throw new BusinessRuleException("The courier does not exist or is inactive.",
                        new Dictionary<string, string[]> { [nameof(ShipOrderRequest.CourierId)] = new[] { "The courier does not exist or is inactive." } })
                    .WithKey("orders.courier_unusable");
            }

            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == OrderStatus.Confirmed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Shipped)
                    .SetProperty(o => o.CourierId, courierId)
                    .SetProperty(o => o.TrackingNumber, tracking)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException("Only a confirmed order can be shipped.").WithKey("orders.not_confirmed")
                    : NotFoundException.ForEntity(nameof(Order));
            }

            return (await GetByIdAsync(id))!;
        }
               
        public async Task<Order> DeliverAsync(int id)
        {
            var userId = _currentUser.Id!.Value;
            var now = DateTime.UtcNow;

            await using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                await MoveAsync(id, OrderStatus.Shipped, OrderStatus.Delivered, "orders.not_shipped", "Only a shipped order can be delivered.");

                await _context.OrderPayments
                    .Where(p => p.OrderId == id && p.Method == PaymentMethod.CashOnDelivery && p.Status == PaymentStatus.Pending)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(p => p.Status, PaymentStatus.Paid)
                        .SetProperty(p => p.PaidAt, (DateTime?)now)
                        .SetProperty(p => p.RecordedByUserId, (int?)userId)
                        .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

                await transaction.CommitAsync();
            }

            return (await GetByIdAsync(id))!;
        }

        public async Task<Order> CancelAsync(int id, CancelOrderRequest request)
        {
            var userId = _currentUser.Id!.Value;

            await RunAsync(async () =>
            {
                await CancelOrder(id, request, userId);
                return id;
            });

            return (await GetByIdAsync(id))!;
        }

        private async Task MoveAsync(int id, OrderStatus from, OrderStatus to, string key, string message)
        {
            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == from)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, to)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException(message).WithKey(key)
                    : NotFoundException.ForEntity(nameof(Order));
            }
        }

        private async Task<int> SaveOrder(OrderPlan plan, ManualOrderRequest request, int userId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var now = DateTime.UtcNow;
            var number = await NextNumberAsync();
            var paid = request.Payment.Status == PaymentStatus.Paid;
            var reference = string.IsNullOrWhiteSpace(request.Payment.Reference) ? null : request.Payment.Reference.Trim();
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
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                CreatedByUserId = userId,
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
                    Amount = plan.Gross,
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

            _dbSet.Add(order);
            await _context.SaveChangesAsync();

            if (plan.CouponId is int couponId)
                await UseCouponAsync(couponId, order, request.CustomerId);

            _stock.RecordSold(order, userId, taken);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return order.id;
        }

        private async Task CancelOrder(int id, CancelOrderRequest request, int userId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var now = DateTime.UtcNow;

            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == OrderStatus.Confirmed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.CancelledAt, (DateTime?)now)
                    .SetProperty(o => o.CancelledByUserId, (int?)userId)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException("Only a confirmed order can be cancelled.").WithKey("orders.not_cancellable")
                    : NotFoundException.ForEntity(nameof(Order));
            }

            var order = await _dbSet.Include(o => o.Lines).FirstAsync(o => o.id == id);
            var cancelNote = Clean(request.Note);

            if (cancelNote != null)
                order.Note = string.IsNullOrEmpty(order.Note) ? "Cancelled: " + cancelNote : order.Note + "\nCancelled: " + cancelNote;

            await GiveCouponBackAsync(order);

            await _stock.RestockAsync(order, cancelNote, userId);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        protected async Task UseCouponAsync(int couponId, Order order, int? customerId)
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

        protected async Task GiveCouponBackAsync(Order order)
        {
            if (order.CouponId is not int couponId)
                return;

            var usage = await _context.CouponUsages.FirstOrDefaultAsync(u => u.OrderId == order.id && !u.IsCancelled);

            if (usage == null)
                return;

            usage.IsCancelled = true;

            var coupon = await _context.Coupons.FirstAsync(c => c.id == couponId);

            if (coupon.UsageCount > 0)
                coupon.UsageCount--;
        }

        private async Task<OrderPlan> PlanAsync(ManualOrderRequest request)
        {
            var errors = new Dictionary<string, string[]>();

            if (request.CustomerId is int customerId && !await _context.Customers.AnyAsync(c => c.id == customerId && c.IsActive))
                errors[nameof(ManualOrderRequest.CustomerId)] = new[] { "The customer does not exist or is inactive." };

            if (!await _context.ShippingMethods.AnyAsync(m => m.id == request.ShippingMethodId && m.IsActive))
                errors[nameof(ManualOrderRequest.ShippingMethodId)] = new[] { "The shipping method does not exist or is inactive." };

            if (!(await _settings.GetAsync()).IsPaymentEnabled(request.Payment.Method))
                errors[nameof(ManualOrderRequest.Payment)] = new[] { "This payment method is turned off in Settings." };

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
                var message = request.DiscountType != null
                    ? "Use either a coupon or a discount, not both."
                    : (coupon = await CouponRules.EvaluateAsync(_context, request.CouponCode, request.CustomerId, lines.Select(l => new CouponLine(l.ProductId, l.LineTotal)).ToList())) is { Valid: false } bad ? bad.Message : null;

                if (message != null)
                    throw BusinessRuleException.ForField(nameof(ManualOrderRequest.CouponCode), message);

                discount = coupon!.Discount;
            }

            var today = DateTime.UtcNow;
            var date = request.OrderDate?.Date ?? today.Date;

            return new OrderPlan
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

        private static BusinessRuleException PaymentMethodOff(string field) =>
            (BusinessRuleException)new BusinessRuleException("This payment method is turned off in Settings.", new Dictionary<string, string[]> { [field] = new[] { "This payment method is turned off in Settings." } })
                .WithKey("orders.payment_method_off");

        private static BusinessRuleException ManualOnly() =>
            (BusinessRuleException)new BusinessRuleException("Orders are created with POST /api/Order/manual and changed with the order actions.").WithKey("orders.manual_only");

        private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static bool IsRetryable(Exception ex) => ex switch
        {
            DbUpdateConcurrencyException => true,
            DbUpdateException { InnerException: SqlException sql } => IsRetryableSql(sql),
            SqlException sql => IsRetryableSql(sql),
            _ => false
        };

        private static bool IsRetryableSql(SqlException sql) =>
            sql.Number is Deadlock or UniqueIndexViolation or UniqueConstraintViolation;
    }
}
