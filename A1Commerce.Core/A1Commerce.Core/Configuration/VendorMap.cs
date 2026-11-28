using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class VendorMap : IEntityTypeConfiguration<Vendor>
    {
        public void Configure(EntityTypeBuilder<Vendor> builder)
        {
            builder.ToTable("Vendors");

            // Lengths must match VendorValidator.
            builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
            builder.Property(x => x.ContactPerson).HasMaxLength(200);
            builder.Property(x => x.Email).HasMaxLength(200);
            builder.Property(x => x.Phone).HasMaxLength(50);
            builder.Property(x => x.Address).HasMaxLength(500);
            builder.Property(x => x.Note).HasMaxLength(2000);

            // Sentinel true (matching the C# initializer) so EF still sends an explicit false.
            builder.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);

            // The collation ignores case: "Acme" and "acme" collide.
            builder.HasIndex(x => x.Name).IsUnique();
        }
    }
}
