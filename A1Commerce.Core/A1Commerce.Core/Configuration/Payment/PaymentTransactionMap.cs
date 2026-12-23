using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class PaymentTransactionMap : IEntityTypeConfiguration<PaymentTransaction>
    {
        public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
        {
            builder.ToTable("PaymentTransactions", t => t.HasCheckConstraint("CK_PaymentTransactions_Amount", "[Amount] >= 0"));

            builder.Property(x => x.TransactionReference).IsRequired().HasMaxLength(100);
            builder.Property(x => x.ProviderTransactionId).HasMaxLength(100);
            builder.Property(x => x.Amount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(3);
            builder.Property(x => x.ResponseCode).HasMaxLength(100);

            builder.HasIndex(x => x.TransactionReference).IsUnique();
            builder.HasIndex(x => new { x.OrderPaymentId, x.Type });
            builder.HasIndex(x => new { x.Provider, x.ProviderTransactionId });

            builder.HasOne(x => x.OrderPayment).WithMany().HasForeignKey(x => x.OrderPaymentId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
