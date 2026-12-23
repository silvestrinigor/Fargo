using Fargo.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class ItemParentContainerHistoryPostgresTemporalConfiguration : IEntityTypeConfiguration<ItemParentContainerHistoryPostgresTemporal>
{
    /// <remarks>
    /// <see cref="ItemParentContainerHistoryPostgresTemporal.ValidFrom"/> defaults to <c>now()</c>, so a row
    /// created directly starts now; the history trigger sets it explicitly, so the default is only a fallback.
    /// The item foreign key cascades on delete; the container foreign key is set to <see langword="null"/>, so
    /// removing a former container keeps the fact that the item lived there.
    /// </remarks>
    public void Configure(EntityTypeBuilder<ItemParentContainerHistoryPostgresTemporal> builder)
    {
        builder.ToTable("item_parent_container_history");

        builder.HasKey(i => i.Id);

        // History population and non-overlap are maintained in the database, not through the typed EF temporal
        // API, which needs Npgsql v11 (preview, net11.0 + EF Core 11) and PostgreSQL 18+. A trigger on the
        // "items" table closes the current open period (ValidTo null) at a container change and opens a new one.
        // That close-then-open guarantees non-overlap by construction, so no exclusion constraint is kept; the
        // periods are indexed with plain b-trees for the point-in-time reads. The trigger is created in raw SQL
        // by the migration, so it is intentionally not expressed here.
        builder
        .Property(x => x.ValidFrom)
        .HasDefaultValueSql("now()");

        // Serve the point-in-time reads: per-item lookups and the container-walk join on the parent side, both
        // filtering valid_from <= at AND (valid_to IS NULL OR valid_to > at).
        builder.HasIndex(x => new { x.ItemGuid, x.ValidFrom });

        builder.HasIndex(x => new { x.ParentItemContainerGuid, x.ValidFrom });

        builder
        .HasOne(x => x.Item)
        .WithMany()
        .HasForeignKey(x => x.ItemGuid)
        .OnDelete(DeleteBehavior.Cascade);

        builder
        .HasOne(x => x.ParentItemContainer)
        .WithMany()
        .HasForeignKey(x => x.ParentItemContainerGuid)
        .OnDelete(DeleteBehavior.SetNull);
    }
}
