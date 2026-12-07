using Fargo.Core.Events;
using Fargo.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.ToTable("settings");

        builder.HasKey(x => x.Guid);

        // One value per key and scope. Two partial indexes instead of one, because a plain unique index treats every
        // null scope as distinct and would allow two general values of the same key.
        builder.HasIndex(x => x.Key)
            .IsUnique()
            .HasFilter("scope IS NULL")
            .HasDatabaseName("ix_settings_key_general");

        builder.HasIndex(x => new { x.Key, x.Scope })
            .IsUnique()
            .HasFilter("scope IS NOT NULL")
            .HasDatabaseName("ix_settings_key_scope");

        // The scope is an event type, so it references the event type reference table. Nullable, so it cannot use
        // HasEnumForeignKey.
        builder
        .HasOne<EnumLookup<EventType>>()
        .WithMany()
        .HasForeignKey(x => x.Scope)
        .OnDelete(DeleteBehavior.Restrict)
        .HasConstraintName("fk_settings_event_types_scope");
    }
}
