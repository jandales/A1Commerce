using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Tests.Infrastructure;

namespace A1Commerce.Tests.Reports
{
    public sealed class ReportSeed
    {
        public const string From = "2020-02-01";
        public const string To = "2020-02-29";

        public int ShirtId { get; private set; }
        public int CapId { get; private set; }
        public int CustomerOneId { get; private set; }
        public int CustomerTwoId { get; private set; }
        public int CustomerThreeId { get; private set; }

        private static readonly SemaphoreSlim Gate = new(1, 1);
        private static ReportSeed? _instance;

        public static async Task<ReportSeed> GetAsync(DatabaseFixture db)
        {
            await Gate.WaitAsync();

            try
            {
                return _instance ??= await new ReportSeed().BuildAsync(db);
            }
            finally
            {
                Gate.Release();
            }
        }

        private async Task<ReportSeed> BuildAsync(DatabaseFixture db)
        {
            var shirt = await db.CreateProductAsync("Report shirt");
            var cap = await db.CreateProductAsync("Report cap");
            ShirtId = shirt.id;
            CapId = cap.id;

            await using var context = db.CreateContext();

            var method = new ShippingMethod { Name = $"Report ship {Guid.NewGuid():N}", Fee = 0m };
            var customers = new[] { NewCustomer("one"), NewCustomer("two"), NewCustomer("three") };
            context.AddRange(customers);
            context.ShippingMethods.Add(method);
            await context.SaveChangesAsync();

            CustomerOneId = customers[0].id;
            CustomerTwoId = customers[1].id;
            CustomerThreeId = customers[2].id;

            var s = (Shirt: shirt.id, Cap: cap.id);

            Add(context, db, method.id, "2020-02-10T02:00:00", OrderStatus.Confirmed, OrderChannel.Facebook, CustomerOneId, PaymentMethod.CashOnDelivery, PaymentStatus.Pending, shipping: 50, discount: 25,
                (s.Shirt, 2, 100m, 40m), (s.Cap, 1, 50m, null));
            Add(context, db, method.id, "2020-02-12T02:00:00", OrderStatus.Shipped, OrderChannel.Website, CustomerOneId, PaymentMethod.CashOnDelivery, PaymentStatus.Pending, shipping: 0, discount: 0,
                (s.Shirt, 1, 100m, 40m));
            Add(context, db, method.id, "2020-02-15T02:00:00", OrderStatus.Delivered, OrderChannel.Instagram, CustomerTwoId, PaymentMethod.GCash, PaymentStatus.Paid, shipping: 20, discount: 0,
                (s.Cap, 2, 50m, null));
            Add(context, db, method.id, "2020-02-20T02:00:00", OrderStatus.Confirmed, OrderChannel.Phone, null, PaymentMethod.BankTransfer, PaymentStatus.Awaiting, shipping: 0, discount: 10,
                (s.Shirt, 1, 100m, 40m));
            Add(context, db, method.id, "2020-02-22T02:00:00", OrderStatus.Cancelled, OrderChannel.Website, CustomerTwoId, PaymentMethod.Cash, PaymentStatus.Paid, shipping: 0, discount: 0,
                (s.Shirt, 5, 100m, 40m));
            Add(context, db, method.id, "2020-02-29T15:30:00", OrderStatus.Confirmed, OrderChannel.Website, CustomerThreeId, PaymentMethod.Cash, PaymentStatus.Paid, shipping: 0, discount: 0,
                (s.Shirt, 1, 100m, 40m));
            Add(context, db, method.id, "2020-02-29T16:30:00", OrderStatus.Confirmed, OrderChannel.Website, CustomerThreeId, PaymentMethod.Cash, PaymentStatus.Paid, shipping: 0, discount: 0,
                (s.Shirt, 1, 100m, 40m));
            Add(context, db, method.id, "2020-01-20T02:00:00", OrderStatus.Delivered, OrderChannel.Website, CustomerTwoId, PaymentMethod.Cash, PaymentStatus.Paid, shipping: 0, discount: 0,
                (s.Cap, 1, 50m, null));

            await context.SaveChangesAsync();

            return this;
        }

        private static Customer NewCustomer(string name)
        {
            var id = Guid.NewGuid().ToString("N")[..10];
            return new Customer { Name = $"Report {name}", Email = $"r{id}@test.local", NormalizedEmail = $"R{id}@TEST.LOCAL", PasswordHash = "x" };
        }

        private void Add(
            A1Commerce.Infrastructure.I25DbContext context, DatabaseFixture db, int shippingMethodId, string utc, OrderStatus status, OrderChannel channel,
            int? customerId, PaymentMethod method, PaymentStatus paymentStatus, decimal shipping, decimal discount,
            params (int ProductId, int Quantity, decimal Price, decimal? Cost)[] lines)
        {
            var items = lines.Sum(l => l.Quantity * l.Price);
            var gross = items + shipping - discount;

            var order = new Order
            {
                Number = "T-" + Guid.NewGuid().ToString("N")[..16],
                CustomerId = customerId,
                Channel = channel,
                Status = status,
                OrderDate = DateTime.SpecifyKind(DateTime.Parse(utc), DateTimeKind.Utc),
                ShippingMethodId = shippingMethodId,
                Subtotal = items,
                ShippingCharge = shipping,
                DiscountType = discount > 0 ? DiscountType.Amount : null,
                DiscountValue = discount,
                DiscountAmount = discount,
                GrossTotal = gross,
                CreatedByUserId = db.UserId,
                Payment = new OrderPayment { Method = method, Status = paymentStatus, Amount = gross }
            };

            foreach (var l in lines)
            {
                order.Lines.Add(new OrderItem
                {
                    ProductId = l.ProductId,
                    ProductName = l.ProductId == ShirtId ? "Report shirt" : "Report cap",
                    Quantity = l.Quantity,
                    UnitPrice = l.Price,
                    LineTotal = l.Quantity * l.Price,
                    UnitCost = l.Cost
                });
            }

            context.Orders.Add(order);
        }
    }
}
