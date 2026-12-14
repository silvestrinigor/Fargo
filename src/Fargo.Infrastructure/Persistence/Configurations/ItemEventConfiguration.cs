using Fargo.Core.Entities.Articles;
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

        // An item event belongs to its item: deleting the item deletes its events. For a stock event the item is the
        // container, so deleting a container deletes its stock history.
        builder
        .HasOne(x => x.Item)
        .WithMany()
        .HasForeignKey(x => x.ItemGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // The stocked article of a stock event. Deleting the article deletes its stock events in every container.
        builder
        .HasOne<Article>()
        .WithMany()
        .HasForeignKey(x => x.ArticleGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // The stock queries sum the events of one article in a set of containers.
        builder.HasIndex(x => new { x.ArticleGuid, x.ItemGuid });

        builder.HasIndex(x => x.CorrelationGuid);

        builder.Property(x => x.Quantity);

        builder.Ignore(x => x.UsedMass);

        builder.Ignore(x => x.MaxMass);

        builder.HasMass("usedMass", "item_events");

        builder.HasMass("maxMass", "item_events");
    }
}
