using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class ArticleStockCompactionConfiguration : IEntityTypeConfiguration<ArticleStockCompaction>
{
    public void Configure(EntityTypeBuilder<ArticleStockCompaction> builder)
    {
        builder.ToTable("article_stock_compactions");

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
