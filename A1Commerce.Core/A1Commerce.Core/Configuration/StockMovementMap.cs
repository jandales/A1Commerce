using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class StockMovementMap : IEntityTypeConfiguration<StockMovement>
    {
        public void Configure(EntityTypeBuilder<StockMovement> builder)
        {
            builder.ToTable("StockMovements", t => t.HasCheckConstraint("CK_StockMovements_Source", "[StockReceiptId] IS NULL OR [OrderId] IS NULL"));

            builder.Property(x => x.Note).HasMaxLength(500);
            builder.Ignore(x => x.VariantName);

            builder.HasOne<ProductAttributeValue>().WithMany().HasForeignKey(x => x.ProductAttributeId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProductAttributeValue>().WithMany().HasForeignKey(x => x.ProductAttributeValueId).OnDelete(DeleteBehavior.Restrict);

            // A product's history in date order.
            builder.HasIndex(x => new { x.ProductId, x.CreateAt });
            builder.HasIndex(x => new { x.Reason, x.CreateAt });

            builder.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.StockReceipt)
                .WithMany()
                .HasForeignKey(x => x.StockReceiptId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
