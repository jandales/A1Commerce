using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class CouponMap : IEntityTypeConfiguration<Coupon>
    {
        public void Configure(EntityTypeBuilder<Coupon> builder)
        {
            builder.ToTable("Coupons", t =>
            {
                t.HasCheckConstraint("CK_Coupons_Amount", "[Amount] >= 0");
                t.HasCheckConstraint("CK_Coupons_MinSpend", "[MinSpend] >= 0");
                t.HasCheckConstraint("CK_Coupons_MaxDiscount", "[MaxDiscount] >= 0");
                t.HasCheckConstraint("CK_Coupons_UsageLimit", "[UsageLimit] >= 0");
                t.HasCheckConstraint("CK_Coupons_PerCustomerLimit", "[PerCustomerLimit] >= 0");
                t.HasCheckConstraint("CK_Coupons_UsageCount", "[UsageCount] >= 0");
                t.HasCheckConstraint("CK_Coupons_Percent", "[Type] <> 0 OR [Amount] <= 100");
            });

            builder.Property(x => x.Code).IsRequired().HasMaxLength(40);
            builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Description).HasMaxLength(500);
            builder.Property(x => x.Amount).HasColumnType("decimal(12,2)");
            builder.Property(x => x.MinSpend).HasColumnType("decimal(12,2)");
            builder.Property(x => x.MaxDiscount).HasColumnType("decimal(12,2)");
            builder.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);

            builder.HasIndex(x => x.Code).IsUnique();
            builder.HasMany(x => x.Products).WithOne(x => x.Coupon).HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
