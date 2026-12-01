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

        builder
        .Property(x => x.ChangedFields)
        .HasColumnType("text[]")
        .HasConversion(
            fields => fields.ToArray(),
            fields => fields.ToList(),
            new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<IReadOnlyList<string>>(
                (a, b) => a!.SequenceEqual(b!),
                fields => fields.Aggregate(0, (hash, field) => HashCode.Combine(hash, field)),
                fields => fields.ToList()));
    }
}