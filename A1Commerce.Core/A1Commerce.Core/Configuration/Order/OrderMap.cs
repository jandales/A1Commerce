using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class OrderMap : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.ToTable("Orders", t =>
            {
                t.HasCheckConstraint("CK_Orders_ShippingCharge", "[ShippingCharge] >= 0");
                t.HasCheckConstraint("CK_Orders_DiscountAmount", "[DiscountAmount] >= 0");
                t.HasCheckConstraint("CK_Orders_GrossTotal", "[GrossTotal] >= 0");
            });

            builder.Property(x => x.Number).IsRequired().HasMaxLength(20);
            builder.Property(x => x.Note).HasMaxLength(2000);
            builder.Property(x => x.TrackingNumber).HasMaxLength(100);
            builder.Property(x => x.CouponCode).HasMaxLength(40);
            builder.Property(x => x.Subtotal).HasColumnType("decimal(12,2)");
            builder.Property(x => x.ShippingCharge).HasColumnType("decimal(12,2)");
            builder.Property(x => x.DiscountValue).HasColumnType("decimal(12,2)");
            builder.Property(x => x.DiscountAmount).HasColumnType("decimal(12,2)");
            builder.Property(x => x.GrossTotal).HasColumnType("decimal(12,2)");
            builder.Ignore(x => x.CreatedByName);

            builder.HasIndex(x => x.Number).IsUnique();
            builder.HasIndex(x => x.CustomerId);
            builder.HasIndex(x => x.Status);
            builder.HasIndex(x => x.Channel);
            builder.HasIndex(x => x.OrderDate);
            builder.HasIndex(x => new { x.OrderDate, x.Status });
            builder.HasIndex(x => x.CourierId);

            builder.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.ShippingMethod).WithMany().HasForeignKey(x => x.ShippingMethodId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.Courier).WithMany().HasForeignKey(x => x.CourierId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(x => x.CancelledByUserId).OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(x => x.Lines).WithOne(x => x.Order).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.Address).WithOne(x => x.Order).HasForeignKey<OrderAddress>(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.Payment).WithOne(x => x.Order).HasForeignKey<OrderPayment>(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
