using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ItemEventConfiguration : IEntityTypeConfiguration<ItemEvent>
{
    public void Configure(EntityTypeBuilder<ItemEvent> builder)
    {
        builder.ToTable("item_events");

        builder.HasIndex(x => x.ContainerGuid);

        // A container event belongs to its container item: deleting the item deletes its events.
        builder
        .HasOne(x => x.Container)
        .WithMany()
        .HasForeignKey(x => x.ContainerGuid)
        .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(x => x.UsedMass);
        builder.Ignore(x => x.MaxMass);

        builder.HasMass("usedMass", "item_events");
        builder.HasMass("maxMass", "item_events");
    }
}