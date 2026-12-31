using Fargo.Core.Entities.SupplyOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class SupplyOrderReceiptLineConfiguration : IEntityTypeConfiguration<SupplyOrderReceiptLine>
{
    public void Configure(EntityTypeBuilder<SupplyOrderReceiptLine> builder)
    {
        builder.ToTable("supply_order_receipt_lines");

        builder.HasKey(x => x.Guid);

        builder.Property(x => x.Quantity);

        // A primitive collection: a uuid[] column in PostgreSQL. Empty for an event-tracked article.
        builder.Property(x => x.CreatedItemGuids).HasColumnType("uuid[]");

        // The owning receipt relationship (inverse side) is declared on the SupplyOrderReceipt configuration via
        // HasMany(x => x.Lines).

        builder
        .HasOne(x => x.Article)
        .WithMany()
        .HasForeignKey(x => x.ArticleGuid)
        .OnDelete(DeleteBehavior.Restrict);
    }
}
