using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class CustomerRefreshTokenMap : IEntityTypeConfiguration<CustomerRefreshToken>
    {
        public void Configure(EntityTypeBuilder<CustomerRefreshToken> builder)
        {
            builder.ToTable("CustomerRefreshTokens");

            builder.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
            builder.HasIndex(x => x.TokenHash).IsUnique();
            builder.HasIndex(x => new { x.CustomerId, x.FamilyId });

            builder.HasOne<Customer>()
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
