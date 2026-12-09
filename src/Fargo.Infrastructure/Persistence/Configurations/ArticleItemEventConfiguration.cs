using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ArticleItemEventConfiguration : IEntityTypeConfiguration<ArticleItemEvent>
{
    public void Configure(EntityTypeBuilder<ArticleItemEvent> builder)
    {
        builder.ToTable("article_item_events");

        builder.HasIndex(x => x.ArticleGuid);

        // Not a foreign key: the events of an item must outlive it.
        builder.HasIndex(x => x.ItemGuid);

        // An item event belongs to its article: deleting the article deletes its events. The events of a deleted
        // item stay, because ItemGuid is not a foreign key.
        builder
        .HasOne(x => x.Article)
        .WithMany()
        .HasForeignKey(x => x.ArticleGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // The container guids are not foreign keys: an event keeps naming a container after it is deleted, and the
        // stock inside a deleted container is out of the system. The inventory queries filter by them.
        builder.HasIndex(x => x.FromItemContainerGuid);

        builder.HasIndex(x => x.ToItemContainerGuid);

        // Groups the events of one assembly or disassembly; the GetAssembly/ListAssemblies queries filter by it.
        builder.HasIndex(x => x.OperationGuid);

        builder.Property(x => x.ProducedAt);
    }
}
