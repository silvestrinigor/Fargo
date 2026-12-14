using Fargo.Core.Entities.Items;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("items");

        builder.HasIndex(x => x.ArticleGuid);

        // The assembly component pick and the article inventory filter items of an article by status.
        builder.HasIndex(x => new { x.ArticleGuid, x.Status });

        builder.HasIndex(x => x.ParentItemContainerGuid);

        builder.HasIndex(x => x.Status);

        builder.Property(x => x.ProducedAt);

        builder.Property(x => x.ExpiredNotifiedAt);

        // Filtering and sorting by expiry, and finding the expired items that were not reported yet. An item without an
        // expiry never matches either.
        builder.HasIndex(x => x.ExpiresAt).HasFilter("expires_at IS NOT NULL");

        builder
        .HasOne(x => x.Article)
        .WithMany()
        .HasForeignKey(x => x.ArticleGuid)
        .OnDelete(DeleteBehavior.Restrict);

        builder
        .HasOne(i => i.ParentItemContainer)
        .WithMany()
        .HasForeignKey(i => i.ParentItemContainerGuid)
        .OnDelete(DeleteBehavior.Cascade);
    }
}
