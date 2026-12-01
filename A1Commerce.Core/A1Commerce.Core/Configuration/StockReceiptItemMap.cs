using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class StockReceiptItemMap : IEntityTypeConfiguration<StockReceiptItem>
    {
        public void Configure(EntityTypeBuilder<StockReceiptItem> builder)
        {
            // Last line of defence; StockReceiptItemValidator gives the friendly errors first.
            builder.ToTable("StockReceiptItems", t =>
            {
                t.HasCheckConstraint("CK_StockReceiptItems_QtyReceived", "[QtyReceived] >= 1");
                t.HasCheckConstraint("CK_StockReceiptItems_QtyDamaged", "[QtyDamaged] >= 0 AND [QtyDamaged] <= [QtyReceived]");
                t.HasCheckConstraint("CK_StockReceiptItems_UnitCost", "[UnitCost] IS NULL OR [UnitCost] >= 0");
            });

            builder.Property(x => x.UnitCost).HasPrecision(18, 2);

            // Display only, filled when reading a receipt.
            builder.Ignore(x => x.ProductName);
            builder.Ignore(x => x.VariantName);

            // A product variant appears once per receipt. Also serves as the StockReceiptId index.
            builder.HasIndex(x => new { x.StockReceiptId, x.ProductId, x.ProductAttributeId, x.ProductAttributeValueId }).IsUnique().HasFilter(null);

            builder.HasOne<ProductAttributeValue>().WithMany().HasForeignKey(x => x.ProductAttributeId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProductAttributeValue>().WithMany().HasForeignKey(x => x.ProductAttributeValueId).OnDelete(DeleteBehavior.Restrict);

            // A product with receipt history cannot be deleted.
            builder.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
