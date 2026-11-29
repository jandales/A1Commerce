using A1Commerce.Core.Enums;
using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A1Commerce.Core.Configuration
{
    public class StockReceiptMap : IEntityTypeConfiguration<StockReceipt>
    {
        public void Configure(EntityTypeBuilder<StockReceipt> builder)
        {
            builder.ToTable("StockReceipts");

            // Lengths must match StockReceiptValidator.
            builder.Property(x => x.Number).IsRequired().HasMaxLength(20);
            builder.Property(x => x.Reference).HasMaxLength(100);
            builder.Property(x => x.Note).HasMaxLength(2000);
            builder.Property(x => x.Status).HasDefaultValue(ReceiptStatus.Draft);
            builder.Property(x => x.SourceType).HasDefaultValue(ReceiptSourceType.Direct);

            // Computed from Status, not a column.
            builder.Ignore(x => x.IsPosted);

            // Numbers come from the ReceiptNumbers sequence; the unique index is the backstop.
            builder.HasIndex(x => x.Number).IsUnique();

            // List page: filter by status, sort by date.
            builder.HasIndex(x => new { x.Status, x.ReceivedAt });

            // A vendor with receipts cannot be deleted.
            builder.HasOne(x => x.Vendor)
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Lines belong to the receipt (only drafts can be deleted).
            builder.HasMany(x => x.Lines)
                .WithOne(x => x.StockReceipt)
                .HasForeignKey(x => x.StockReceiptId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
