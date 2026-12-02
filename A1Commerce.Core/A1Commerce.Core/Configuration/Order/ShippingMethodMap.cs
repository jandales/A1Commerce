using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class ShippingMethodMap : IEntityTypeConfiguration<ShippingMethod>
    {
        public void Configure(EntityTypeBuilder<ShippingMethod> builder)
        {
            builder.ToTable("ShippingMethods", t => t.HasCheckConstraint("CK_ShippingMethods_Fee", "[Fee] >= 0"));

            builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Fee).HasColumnType("decimal(12,2)");
            builder.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);

            builder.HasIndex(x => x.Name).IsUnique();
        }
    }
}
