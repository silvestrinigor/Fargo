using Fargo.Core.Entities.Items;
using Fargo.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

internal sealed class ItemContainerMetricsConfiguration : IEntityTypeConfiguration<ItemContainerMetrics>
{
    public void Configure(EntityTypeBuilder<ItemContainerMetrics> builder)
    {
        builder.ToTable("item_container_metrics");

        builder.HasKey(x => x.ContainerGuid);

        builder.Property(x => x.DirectLostMassInGrams).HasDefaultValue(0d);

        builder.Property(x => x.DirectLostVolumeInCubicMillimeters).HasDefaultValue(0d);

        // The figure goes with its container.
        builder
        .HasOne<Item>()
        .WithOne()
        .HasForeignKey<ItemContainerMetrics>(x => x.ContainerGuid)
        .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ItemContainerMetricsMarkConfiguration : IEntityTypeConfiguration<ItemContainerMetricsMark>
{
    public void Configure(EntityTypeBuilder<ItemContainerMetricsMark> builder)
    {
        builder.ToTable("item_container_metrics_dirty");

        builder.HasKey(x => x.ContainerGuid);

        // Set by the database triggers that insert the marks; the recalculation takes the oldest first.
        builder.Property(x => x.MarkedAt).HasDefaultValueSql("clock_timestamp()");

        builder.HasIndex(x => x.MarkedAt);
    }
}
