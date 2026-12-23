using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class PaymentWebhookMap : IEntityTypeConfiguration<PaymentWebhook>
    {
        public void Configure(EntityTypeBuilder<PaymentWebhook> builder)
        {
            builder.ToTable("PaymentWebhooks");

            builder.Property(x => x.ProviderEventId).IsRequired().HasMaxLength(100);
            builder.Property(x => x.EventType).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Payload).IsRequired();

            builder.HasIndex(x => new { x.Provider, x.ProviderEventId }).IsUnique();
            builder.HasIndex(x => x.ProcessingStatus);
        }
    }
}
