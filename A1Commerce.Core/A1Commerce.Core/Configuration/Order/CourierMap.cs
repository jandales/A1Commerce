using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class CourierMap : IEntityTypeConfiguration<Courier>
    {
        public void Configure(EntityTypeBuilder<Courier> builder)
        {
            builder.ToTable("Couriers", t => t.HasCheckConstraint("CK_Couriers_Position", "[Position] >= 0"));

            builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
            builder.Property(x => x.TrackingLink).HasMaxLength(500);
            builder.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);

            builder.HasIndex(x => x.Name).IsUnique();
        }
    }
}
