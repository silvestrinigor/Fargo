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

        builder.HasIndex(x => x.ParentItemContainerGuid);

        builder.Property(x => x.Status).HasDefaultValue(ItemStatus.Active);

        // Not a foreign key: the container can be deleted while the item is lost, and finding it then leaves it loose.
        builder.Property(x => x.LostFromContainerGuid);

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
