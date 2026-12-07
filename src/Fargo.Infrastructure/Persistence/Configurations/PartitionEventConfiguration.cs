using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class PartitionEventConfiguration : IEntityTypeConfiguration<PartitionEvent>
{
    public void Configure(EntityTypeBuilder<PartitionEvent> builder)
    {
        builder.ToTable("partition_events");

        builder.HasIndex(x => x.PartitionGuid);

        // A partition event belongs to its partition: deleting the partition deletes its events.
        builder
        .HasOne(x => x.Partition)
        .WithMany()
        .HasForeignKey(x => x.PartitionGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // A primitive collection: a text[] column in PostgreSQL.
        builder.Property(x => x.ChangedFields).HasColumnType("text[]");
    }
}
