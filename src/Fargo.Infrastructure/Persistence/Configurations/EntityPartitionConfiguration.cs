using Fargo.Core.Entities.Partitions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

/// <summary>
/// The single <c>entity_partitions</c> table that holds the partition membership of every kind of entity,
/// replacing the former per-kind join tables.
/// </summary>
public sealed class EntityPartitionConfiguration : IEntityTypeConfiguration<EntityPartition>
{
    public void Configure(EntityTypeBuilder<EntityPartition> builder)
    {
        builder.ToTable("entity_partitions");

        builder.HasKey(x => new { x.EntityGuid, x.PartitionGuid });

        builder
        .HasOne(x => x.Entity)
        .WithMany(x => x.Partitions)
        .HasForeignKey(x => x.EntityGuid)
        .OnDelete(DeleteBehavior.Cascade);

        builder
        .HasOne(x => x.Partition)
        .WithMany()
        .HasForeignKey(x => x.PartitionGuid)
        .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.PartitionGuid);
    }
}
