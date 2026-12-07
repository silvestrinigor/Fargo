using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class ArticleItemEventCompactionConfiguration : IEntityTypeConfiguration<ArticleItemEventCompaction>
{
    public void Configure(EntityTypeBuilder<ArticleItemEventCompaction> builder)
    {
        builder.ToTable("article_item_event_compactions");

        builder.HasKey(x => x.Guid);

        // At most one per article: a later run updates it.
        builder.HasIndex(x => x.ArticleGuid).IsUnique();

        // The compaction explains the opening balances of the article, which go with the article.
        builder
        .HasOne(x => x.Article)
        .WithMany()
        .HasForeignKey(x => x.ArticleGuid)
        .OnDelete(DeleteBehavior.Cascade);
    }
}
