using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class CustomerMap : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.ToTable("Customers");

            builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
            builder.Property(x => x.Email).IsRequired().HasMaxLength(256);
            builder.Property(x => x.NormalizedEmail).IsRequired().HasMaxLength(256);
            builder.Property(x => x.PasswordHash).IsRequired();
            builder.Property(x => x.Phone).HasMaxLength(50);
            builder.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);
            builder.Property(x => x.IsSigned).HasDefaultValue(false);

            builder.HasIndex(x => x.NormalizedEmail).IsUnique();

            builder.HasMany(x => x.Addresses)
                .WithOne()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
