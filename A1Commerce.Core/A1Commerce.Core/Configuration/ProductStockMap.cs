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

            builder.Ignore(x => x.VariantName);

            // One balance row per product variant (both null = a product without options).
            builder.HasIndex(x => new { x.ProductId, x.ProductAttributeId, x.ProductAttributeValueId }).IsUnique().HasFilter(null);

            builder.HasOne<ProductAttributeValue>().WithMany().HasForeignKey(x => x.ProductAttributeId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProductAttributeValue>().WithMany().HasForeignKey(x => x.ProductAttributeValueId).OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
