using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class UserGroupEventConfiguration : IEntityTypeConfiguration<UserGroupEvent>
{
    public void Configure(EntityTypeBuilder<UserGroupEvent> builder)
    {
        builder.ToTable("user_group_events");

        builder.HasIndex(x => x.UserGroupGuid);

        // A user group event belongs to its user group: deleting the user group deletes its events.
        builder
        .HasOne(x => x.UserGroup)
        .WithMany()
        .HasForeignKey(x => x.UserGroupGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // A primitive collection: a text[] column in PostgreSQL.
        builder.Property(x => x.ChangedFields).HasColumnType("text[]");
    }
}
