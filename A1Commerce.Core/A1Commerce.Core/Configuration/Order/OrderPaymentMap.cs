using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class OrderPaymentMap : IEntityTypeConfiguration<OrderPayment>
    {
        public void Configure(EntityTypeBuilder<OrderPayment> builder)
        {
            builder.ToTable("OrderPayments");

            builder.Property(x => x.Amount).HasColumnType("decimal(12,2)");
            builder.Property(x => x.Reference).HasMaxLength(100);

            builder.HasIndex(x => x.OrderId).IsUnique();
            builder.HasIndex(x => x.Status);

            builder.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
