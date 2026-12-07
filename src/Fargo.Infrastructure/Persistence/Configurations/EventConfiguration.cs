using Fargo.Core.Common;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        // Root of the TPT hierarchy: the base lives in "events" and each derived
        // event type is mapped to its own table whose primary key is also a
        // foreign key back to events.guid.
        builder.UseTptMappingStrategy();

        builder.ToTable("events");

        builder.HasKey(x => x.Guid);

        builder.Property(x => x.EventType);

        builder.HasIndex(x => x.EventType);

        // OccurredAt lives on the base table, so point-in-time queries that order
        // or range by it are supported here.
        builder.HasIndex(x => x.OccurredAt);

        // The actor is deliberately not a foreign key: an event stays when the actor is deleted. Events that predate
        // actor tracking get the system actor. ValueGeneratedNever makes EF always send the value.
        builder.Property(x => x.ActorGuid)
            .HasDefaultValue(FargoCoreWellKnowGuids.SystemActorGuid)
            .ValueGeneratedNever();

        builder.HasIndex(x => new { x.ActorGuid, x.OccurredAt });
    }
}
