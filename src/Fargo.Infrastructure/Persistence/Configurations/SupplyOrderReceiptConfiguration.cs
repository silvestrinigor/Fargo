using Fargo.Core.Entities.SupplyOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class SupplyOrderReceiptConfiguration : IEntityTypeConfiguration<SupplyOrderReceipt>
{
    public void Configure(EntityTypeBuilder<SupplyOrderReceipt> builder)
    {
        builder.ToTable("supply_order_receipts");

        builder.HasKey(x => x.Guid);

        builder.Property(x => x.ReceivingContainerGuid);

        builder.Property(x => x.ReceivedAt);

        builder.Property(x => x.ActorGuid);

        builder.Property(x => x.CorrelationGuid);

        builder.HasIndex(x => x.CorrelationGuid);

        // The owning order relationship (inverse side) is declared on the SupplyOrder configuration via
        // HasMany(x => x.Receipts).

        // The container the goods went into. Restrict deletion so removing a container surfaces the receipts that
        // reference it rather than silently dropping them.
        builder
        .HasOne(x => x.ReceivingContainer)
        .WithMany()
        .HasForeignKey(x => x.ReceivingContainerGuid)
        .OnDelete(DeleteBehavior.Restrict);

        builder
        .HasMany(x => x.Lines)
        .WithOne(x => x.Receipt)
        .HasForeignKey(x => x.ReceiptGuid)
        .OnDelete(DeleteBehavior.Cascade);
    }
}
