using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class CouponProductMap : IEntityTypeConfiguration<CouponProduct>
    {
        public void Configure(EntityTypeBuilder<CouponProduct> builder)
        {
            builder.ToTable("CouponProducts");

            builder.HasIndex(x => new { x.CouponId, x.ProductId }).IsUnique();
            builder.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
