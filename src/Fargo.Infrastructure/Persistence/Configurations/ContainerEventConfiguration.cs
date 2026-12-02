using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ContainerEventConfiguration : IEntityTypeConfiguration<ContainerEvent>
{
    public void Configure(EntityTypeBuilder<ContainerEvent> builder)
    {
        builder.ToTable("container_events");

        builder.HasIndex(x => x.ContainerGuid);

        // A container event belongs to its container item: deleting the item deletes its events.
        builder
        .HasOne(x => x.Container)
        .WithMany()
        .HasForeignKey(x => x.ContainerGuid)
        .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(x => x.UsedMass);
        builder.Ignore(x => x.MaxMass);

        builder.HasMass("usedMass", "container_events");
        builder.HasMass("maxMass", "container_events");
    }
}