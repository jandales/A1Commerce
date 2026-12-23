using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Infrastructure
{
    /// <summary>
    /// A real SQL Server database, recreated from the migrations once per test run. SQLite or the in-memory provider
    /// can't run what receiving relies on: the ReceiptNumbers sequence, ExecuteUpdate row locks, check constraints.
    /// Connection string: environment variable A1COMMERCE_TEST_DB, otherwise database A1Commerce_Tests on the local server.
    /// The database is DROPPED at the start of each run: never point it at a database you want to keep.
    /// </summary>
    public sealed class DatabaseFixture : IAsyncLifetime
    {
        public string ConnectionString { get; } =
            Environment.GetEnvironmentVariable("A1COMMERCE_TEST_DB")
            ?? "Server=(local);Database=A1Commerce_Tests;Trusted_Connection=True;TrustServerCertificate=True;";

        public int UserId { get; private set; }

        public int CategoryId { get; private set; }

        public async Task InitializeAsync()
        {
            await using var context = CreateContext(currentUserId: null);

            await context.Database.EnsureDeletedAsync();
            await context.Database.MigrateAsync();

            var user = new User
            {
                Email = "receiver@test.local",
                NormalizedEmail = "RECEIVER@TEST.LOCAL",
                Name = "Receiver",
                PasswordHash = "not-a-real-hash"
            };
            var category = new Category { Name = "Test category", Slug = "test-category" };

            context.AddRange(user, category);
            await context.SaveChangesAsync();

            UserId = user.id;
            CategoryId = category.id;
        }

        public Task DisposeAsync() => Task.CompletedTask;

        /// <summary>A fresh context, as one request would get. Signed in as the test user unless told otherwise.</summary>
        public I25DbContext CreateContext() => CreateContext(UserId);

        private I25DbContext CreateContext(int? currentUserId)
        {
            var options = new DbContextOptionsBuilder<I25DbContext>()
                .UseSqlServer(ConnectionString)
                .Options;

            return new I25DbContext(options, events: null, currentUser: new TestCurrentUser(currentUserId));
        }

        public StockReceiptBusinessLayer Receipts(I25DbContext context) =>
            new(new BaseRepository(context), new TestCurrentUser(UserId));

        public VendorBusinessLayer Vendors(I25DbContext context) => new(new BaseRepository(context), new TestCurrentUser(UserId));

        public ProductStockBusinessLayer Stocks(I25DbContext context) => new(new BaseRepository(context), new TestCurrentUser(UserId));

        /// <summary>A new product with a unique name, so tests don't share stock.</summary>
        public async Task<Product> CreateProductAsync(string? name = null)
        {
            await using var context = CreateContext();
            var unique = Guid.NewGuid().ToString("N")[..10];
            var product = new Product
            {
                Name = name ?? $"Product {unique}",
                Slug = $"product-{unique}",
                CategoryId = CategoryId,
                RegularPrice = 10m
            };

            context.Products.Add(product);
            await context.SaveChangesAsync();
            return product;
        }

        public async Task<Vendor> CreateVendorAsync(bool isActive = true)
        {
            await using var context = CreateContext();
            var vendor = new Vendor { Name = $"Vendor {Guid.NewGuid():N}", IsActive = isActive };

            context.Vendors.Add(vendor);
            await context.SaveChangesAsync();
            return vendor;
        }

        /// <summary>Saves a draft receipt for the given lines (product id, received, damaged, unit cost).</summary>
        public async Task<StockReceipt> CreateDraftAsync(int? vendorId, params (int ProductId, int Received, int Damaged, decimal? Cost)[] lines)
        {
            await using var context = CreateContext();
            var receipt = new StockReceipt
            {
                VendorId = vendorId,
                Reference = "INV-0458",
                Lines = lines.Select(l => new StockReceiptItem
                {
                    ProductId = l.ProductId,
                    QtyReceived = l.Received,
                    QtyDamaged = l.Damaged,
                    UnitCost = l.Cost
                }).ToList()
            };

            await Receipts(context).AddAsync(receipt);
            return receipt;
        }

        public async Task<StockReceipt> PostAsync(int receiptId)
        {
            await using var context = CreateContext();
            return await Receipts(context).PostAsync(receiptId);
        }

        public async Task<ProductStock> StockOfAsync(int productId)
        {
            await using var context = CreateContext();
            return await Stocks(context).GetByProductIdAsync(productId);
        }
    }

    [CollectionDefinition(Name)]
    public class DatabaseCollection : ICollectionFixture<DatabaseFixture>
    {
        public const string Name = "database";
    }

    public sealed class TestCurrentUser : ICurrentUser
    {
        public TestCurrentUser(int? id) => Id = id;

        public bool IsAuthenticated => Id.HasValue;
        public int? Id { get; }
        public string? Email => null;
        public string? Name => null;
        public IReadOnlyCollection<string> Roles => new[] { Core.Auth.Roles.Admin };
        public bool IsInRole(string role) => role == Core.Auth.Roles.Admin;
    }
}
