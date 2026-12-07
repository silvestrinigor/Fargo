using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ArticleEventConfiguration : IEntityTypeConfiguration<ArticleEvent>
{
    public void Configure(EntityTypeBuilder<ArticleEvent> builder)
    {
        builder.ToTable("article_events");

        builder.HasIndex(x => x.ArticleGuid);

        // An article event belongs to its article: deleting the article deletes its events.
        builder
        .HasOne(x => x.Article)
        .WithMany()
        .HasForeignKey(x => x.ArticleGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // A primitive collection: a text[] column in PostgreSQL.
        builder.Property(x => x.ChangedFields).HasColumnType("text[]");
    }
}
