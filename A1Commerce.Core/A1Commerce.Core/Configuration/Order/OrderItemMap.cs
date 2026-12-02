using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class OrderItemMap : IEntityTypeConfiguration<OrderItem>
    {
        public void Configure(EntityTypeBuilder<OrderItem> builder)
        {
            builder.ToTable("OrderItems", t =>
            {
                t.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] > 0");
                t.HasCheckConstraint("CK_OrderItems_UnitPrice", "[UnitPrice] >= 0");
            });

            builder.Property(x => x.ProductName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.VariantName).HasMaxLength(200);
            builder.Property(x => x.UnitPrice).HasColumnType("decimal(12,2)");
            builder.Property(x => x.LineTotal).HasColumnType("decimal(12,2)");
            builder.Property(x => x.UnitCost).HasColumnType("decimal(12,2)");

            builder.HasIndex(x => new { x.OrderId, x.ProductId, x.ProductAttributeId, x.ProductAttributeValueId }).IsUnique();
            builder.HasIndex(x => x.ProductId);

            builder.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
