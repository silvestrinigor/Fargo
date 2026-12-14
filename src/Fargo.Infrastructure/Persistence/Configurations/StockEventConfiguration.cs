using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class StockEventConfiguration : IEntityTypeConfiguration<StockEvent>
{
    public void Configure(EntityTypeBuilder<StockEvent> builder)
    {
        builder.ToTable("stock_events");

        builder.HasIndex(x => x.ContainerGuid);

        // A stock event belongs to its container: deleting the container deletes its stock history.
        builder
        .HasOne(x => x.Container)
        .WithMany()
        .HasForeignKey(x => x.ContainerGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // The stocked article. Deleting the article deletes its stock events in every container.
        builder
        .HasOne<Article>()
        .WithMany()
        .HasForeignKey(x => x.ArticleGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // The stock queries sum the events of one article in a set of containers.
        builder.HasIndex(x => new { x.ArticleGuid, x.ContainerGuid });

        builder.HasIndex(x => x.CorrelationGuid);

        builder.Property(x => x.Quantity);
    }
}
