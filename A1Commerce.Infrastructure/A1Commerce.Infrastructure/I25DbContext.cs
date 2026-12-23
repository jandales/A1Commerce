using Microsoft.EntityFrameworkCore;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Configuration;
using A1Commerce.Core.Events;
using A1Commerce.Infrastructure.Auditing;
using A1Commerce.Infrastructure.Events;


namespace A1Commerce.Infrastructure
{
    public class I25DbContext : DbContext
    {
        private readonly IEventDispatcher? _events;
        private readonly ICurrentUser? _currentUser;

        // The dispatcher and the current user are optional so the context still works (e.g. in EF design-time
        // tools) when events or authentication are not registered.
        public I25DbContext(
            DbContextOptions<I25DbContext> options,
            IEventDispatcher? events = null,
            ICurrentUser? currentUser = null) : base(options)
        {
            _events = events;
            _currentUser = currentUser;
        }

        public DbSet<AuditLog> AuditLogs { get; set; } = null!;
        public DbSet<AuditLogChange> AuditLogChange { get; set; } = null!;

        // Accounts and sign-in
        public DbSet<User> Users { get; set; } = null!;
        public DbSet<Role> Roles { get; set; } = null!;
        public DbSet<UserRole> UserRoles { get; set; } = null!;
        public DbSet<RefreshToken> RefreshTokens { get; set; } = null!;
        public DbSet<PasswordResetToken> PasswordResetTokens { get; set; } = null!;

        // Storefront customers
        public DbSet<Customer> Customers { get; set; } = null!;
        public DbSet<CustomerAddress> CustomerAddresses { get; set; } = null!;
        public DbSet<CustomerEmailVerificationToken> CustomerEmailVerificationTokens { get; set; } = null!;
        public DbSet<CustomerRefreshToken> CustomerRefreshTokens { get; set; } = null!;
        public DbSet<CustomerPasswordResetToken> CustomerPasswordResetTokens { get; set; } = null!;

        // Catalog
        public DbSet<Category> Categories { get; set; } = null!;

        // Written in full: System.Attribute is in scope too.
        public DbSet<Core.Entities.Attribute> Attributes { get; set; } = null!;

        public DbSet<Product> Products { get; set; } = null!;
        public DbSet<ProductAttribute> ProductAttributes { get; set; } = null!;
        public DbSet<ProductAttributeValue> ProductAttributeValues { get; set; } = null!;
        public DbSet<ProductImage> ProductImages { get; set; } = null!;

        // Receiving and stock
        public DbSet<Vendor> Vendors { get; set; } = null!;

        public DbSet<StoreSetting> StoreSettings { get; set; } = null!;
        public DbSet<ShippingMethod> ShippingMethods { get; set; } = null!;
        public DbSet<Courier> Couriers { get; set; } = null!;
        public DbSet<Coupon> Coupons { get; set; } = null!;
        public DbSet<CouponProduct> CouponProducts { get; set; } = null!;
        public DbSet<CouponUsage> CouponUsages { get; set; } = null!;
        public DbSet<Review> Reviews { get; set; } = null!;
        public DbSet<Order> Orders { get; set; } = null!;
        public DbSet<OrderItem> OrderItems { get; set; } = null!;
        public DbSet<OrderAddress> OrderAddresses { get; set; } = null!;
        public DbSet<OrderPayment> OrderPayments { get; set; } = null!;
        public DbSet<PaymentTransaction> PaymentTransactions { get; set; } = null!;
        public DbSet<PaymentWebhook> PaymentWebhooks { get; set; } = null!;
        public DbSet<StockReceipt> StockReceipts { get; set; } = null!;
        public DbSet<StockReceiptItem> StockReceiptItems { get; set; } = null!;
        public DbSet<ProductStock> ProductStocks { get; set; } = null!;
        public DbSet<StockMovement> StockMovements { get; set; } = null!;

        /// <summary>SQL Server sequence that numbers stock receipts (RCV-000123).</summary>
        public const string ReceiptNumberSequence = "ReceiptNumbers";
        public const string OrderNumberSequence = "OrderNumbers";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfiguration(new AuditLogMap());
            modelBuilder.ApplyConfiguration(new AuditLogChangeMap());
            modelBuilder.ApplyConfiguration(new DatabaseNotificationMap());
            modelBuilder.ApplyConfiguration(new UserMap());
            modelBuilder.ApplyConfiguration(new RoleMap());
            modelBuilder.ApplyConfiguration(new UserRoleMap());
            modelBuilder.ApplyConfiguration(new RefreshTokenMap());
            modelBuilder.ApplyConfiguration(new PasswordResetTokenMap());
            modelBuilder.ApplyConfiguration(new CustomerMap());
            modelBuilder.ApplyConfiguration(new CustomerAddressMap());
            modelBuilder.ApplyConfiguration(new CustomerEmailVerificationTokenMap());
            modelBuilder.ApplyConfiguration(new CustomerRefreshTokenMap());
            modelBuilder.ApplyConfiguration(new CustomerPasswordResetTokenMap());
            modelBuilder.ApplyConfiguration(new CategoryMap());
            modelBuilder.ApplyConfiguration(new AttributeMap());
            modelBuilder.ApplyConfiguration(new ProductMap());
            modelBuilder.ApplyConfiguration(new ProductAttributeMap());
            modelBuilder.ApplyConfiguration(new ProductAttributeValueMap());
            modelBuilder.ApplyConfiguration(new ProductImageMap());
            modelBuilder.ApplyConfiguration(new VendorMap());
            modelBuilder.ApplyConfiguration(new StockReceiptMap());
            modelBuilder.ApplyConfiguration(new StockReceiptItemMap());
            modelBuilder.ApplyConfiguration(new ProductStockMap());
            modelBuilder.ApplyConfiguration(new StockMovementMap());
            modelBuilder.ApplyConfiguration(new StoreSettingMap());
            modelBuilder.ApplyConfiguration(new ShippingMethodMap());
            modelBuilder.ApplyConfiguration(new CourierMap());
            modelBuilder.ApplyConfiguration(new CouponMap());
            modelBuilder.ApplyConfiguration(new CouponProductMap());
            modelBuilder.ApplyConfiguration(new CouponUsageMap());
            modelBuilder.ApplyConfiguration(new ReviewMap());
            modelBuilder.ApplyConfiguration(new OrderMap());
            modelBuilder.ApplyConfiguration(new OrderItemMap());
            modelBuilder.ApplyConfiguration(new OrderAddressMap());
            modelBuilder.ApplyConfiguration(new OrderPaymentMap());
            modelBuilder.ApplyConfiguration(new PaymentTransactionMap());
            modelBuilder.ApplyConfiguration(new PaymentWebhookMap());

            // A sequence, not MAX()+1, so two receipts created at the same time never get the same number.
            modelBuilder.HasSequence<long>(ReceiptNumberSequence);
            modelBuilder.HasSequence<long>(OrderNumberSequence);

            DbSeed.Apply(modelBuilder);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
                {
                    modelBuilder.Entity(entityType.ClrType)
                        .Property(nameof(BaseEntity.intConcurrencyId))
                        .IsConcurrencyToken();
                }
            }      
        }

        public override int SaveChanges()
        {
            var events = _events == null ? null : ModelEventCapture.Capture(ChangeTracker);

            var result = SaveChangesWithAudit();

            if (events?.Count > 0)
            {
                // Synchronous save path: wait for the (async) listeners.
                foreach (var @event in events)
                    _events!.DispatchAsync(@event).GetAwaiter().GetResult();
            }

            return result;
        }

        private int SaveChangesWithAudit()
        {
            IncrementConcurrencyIds();

            var pending = AuditTrail.Capture(ChangeTracker);

            if (pending.Count == 0)
                return base.SaveChanges();

            // Data change and its audit rows commit or roll back together.
            using var transaction = Database.CurrentTransaction == null
                ? Database.BeginTransaction()
                : null;

            var result = base.SaveChanges();

            AuditLogs.AddRange(AuditTrail.Complete(pending, DateTime.UtcNow, _currentUser));
            base.SaveChanges();

            transaction?.Commit();

            return result;
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            // Read what is about to change now: after the save, EF resets the states.
            var events = _events == null ? null : ModelEventCapture.Capture(ChangeTracker);

            var result = await SaveChangesWithAuditAsync(cancellationToken);

            // After commit: ids exist and the data can no longer be rolled back.
            if (events?.Count > 0)
            {
                foreach (var @event in events)
                    await _events!.DispatchAsync(@event, cancellationToken);
            }

            return result;
        }

        private async Task<int> SaveChangesWithAuditAsync(CancellationToken cancellationToken)
        {
            IncrementConcurrencyIds();

            var entries = ChangeTracker
                           .Entries()
                           .Where(e => e.Entity is BaseEntity &&
                                       (e.State == EntityState.Added ||
                                        e.State == EntityState.Modified));

            foreach (var entry in entries)
            {
                var entity = (BaseEntity)entry.Entity;

                if (entry.State == EntityState.Added)
                {
                    entity.CreateAt = DateTime.UtcNow;
                    entity.ModifiedAt = DateTime.UtcNow;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entity.ModifiedAt = DateTime.UtcNow;

                    // Don't change CreateAt during an update
                    entry.Property(nameof(BaseEntity.CreateAt)).IsModified = false;
                }
            }

            var pending = AuditTrail.Capture(ChangeTracker);

            if (pending.Count == 0)
                return await base.SaveChangesAsync(cancellationToken);

            // Data change and its audit rows commit or roll back together.
            await using var transaction = Database.CurrentTransaction == null
                ? await Database.BeginTransactionAsync(cancellationToken)
                : null;

            // First save: writes the data and fills database-generated ids for inserts.
            var result = await base.SaveChangesAsync(cancellationToken);

            // Second save: writes the audit rows (base call, so they are not audited themselves).
            AuditLogs.AddRange(AuditTrail.Complete(pending, DateTime.UtcNow, _currentUser));
            await base.SaveChangesAsync(cancellationToken);

            if (transaction != null)
                await transaction.CommitAsync(cancellationToken);

            return result;
        }

        private void IncrementConcurrencyIds()
        {
            foreach (var entry in ChangeTracker.Entries<BaseEntity>().Where(e => e.State == EntityState.Modified))
            {
                entry.Entity.intConcurrencyId = (entry.Entity.intConcurrencyId ?? 0) + 1;
            }
        }
    }
}
