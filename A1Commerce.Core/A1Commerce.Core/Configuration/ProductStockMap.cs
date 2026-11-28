using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class ProductStockMap : IEntityTypeConfiguration<ProductStock>
    {
        public void Configure(EntityTypeBuilder<ProductStock> builder)
        {
            builder.ToTable("ProductStocks", t =>
            {
                t.HasCheckConstraint("CK_ProductStocks_QtyAvailable", "[QtyAvailable] >= 0");
                t.HasCheckConstraint("CK_ProductStocks_QtyDamaged", "[QtyDamaged] >= 0");
            });

            builder.Property(x => x.Cost).HasPrecision(18, 2);

            // One balance row per product.
            builder.HasIndex(x => x.ProductId).IsUnique();

            builder.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
