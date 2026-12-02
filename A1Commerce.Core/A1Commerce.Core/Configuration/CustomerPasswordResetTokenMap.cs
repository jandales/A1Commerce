using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class CustomerPasswordResetTokenMap : IEntityTypeConfiguration<CustomerPasswordResetToken>
    {
        public void Configure(EntityTypeBuilder<CustomerPasswordResetToken> builder)
        {
            builder.ToTable("CustomerPasswordResetTokens");

            builder.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
            builder.HasIndex(x => x.TokenHash).IsUnique();
            builder.HasIndex(x => x.CustomerId);

            builder.HasOne<Customer>()
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
