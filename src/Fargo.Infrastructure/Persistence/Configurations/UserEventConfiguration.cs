using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class UserEventConfiguration : IEntityTypeConfiguration<UserEvent>
{
    public void Configure(EntityTypeBuilder<UserEvent> builder)
    {
        builder.ToTable("user_events");

        builder.HasIndex(x => x.UserGuid);

        // A user event belongs to its user: deleting the user deletes its events.
        builder
        .HasOne(x => x.TargetActor)
        .WithMany()
        .HasForeignKey(x => x.UserGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // A primitive collection: a text[] column in PostgreSQL.
        builder.Property(x => x.ChangedFields).HasColumnType("text[]");
    }
}
