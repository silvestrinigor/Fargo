using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ItemEventConfiguration : IEntityTypeConfiguration<ItemEvent>
{
    public void Configure(EntityTypeBuilder<ItemEvent> builder)
    {
        builder.ToTable("item_events");

        builder.HasIndex(x => x.ItemGuid);

        // An item event belongs to its item: deleting the item deletes its events.
        builder
        .HasOne(x => x.Item)
        .WithMany()
        .HasForeignKey(x => x.ItemGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // An item's own event joins the stock events of its containers through the correlation.
        builder.HasIndex(x => x.CorrelationGuid);

        builder.Ignore(x => x.UsedMass);

        builder.Ignore(x => x.MaxMass);

        builder.HasMass("usedMass", "item_events");

        builder.HasMass("maxMass", "item_events");
    }
}
