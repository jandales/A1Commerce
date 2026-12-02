using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class StoreSettingMap : IEntityTypeConfiguration<StoreSetting>
    {
        private static readonly DateTime Stamp = new(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);

        public void Configure(EntityTypeBuilder<StoreSetting> builder)
        {
            builder.ToTable("StoreSettings", t =>
            {
                t.HasCheckConstraint("CK_StoreSettings_SingleRow", "[id] = 1");
                t.HasCheckConstraint("CK_StoreSettings_LowStock", "[LowStockThreshold] >= 0 AND [LowStockThreshold] <= 1000");
            });

            builder.Property(x => x.id).ValueGeneratedNever();
            builder.Property(x => x.StoreName).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Tagline).HasMaxLength(200);
            builder.Property(x => x.StoreUrl).HasMaxLength(200);
            builder.Property(x => x.StoreEmail).HasMaxLength(256);
            builder.Property(x => x.TimeZone).IsRequired().HasMaxLength(64);
            builder.Property(x => x.DateFormat).IsRequired().HasMaxLength(20);
            builder.Property(x => x.TimeFormat).IsRequired().HasMaxLength(10);
            builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
            builder.Property(x => x.CompanyName).HasMaxLength(150);
            builder.Property(x => x.CompanyAddress).HasMaxLength(200);
            builder.Property(x => x.CompanyCity).HasMaxLength(100);
            builder.Property(x => x.CompanyRegion).HasMaxLength(100);
            builder.Property(x => x.CompanyCountry).HasMaxLength(100);
            builder.Property(x => x.CompanyPostalCode).HasMaxLength(20);
            builder.Property(x => x.CompanyPhone).HasMaxLength(50);

            builder.HasData(new StoreSetting { id = 1, intConcurrencyId = 0, CreateAt = Stamp, ModifiedAt = Stamp });
        }
    }
}
