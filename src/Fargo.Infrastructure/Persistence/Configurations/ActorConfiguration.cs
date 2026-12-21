using Fargo.Core.Entities.Actors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class ActorConfiguration : IEntityTypeConfiguration<Actor>
{
    public void Configure(EntityTypeBuilder<Actor> builder)
    {
        builder.ToTable("actors");

        builder.Property(x => x.ActorType);

        builder.Property(x => x.IsActive);

        // The nameid is held in the entity name (citext), validated as a nameid. Its per-actor-type uniqueness is
        // enforced by the application (the create commands reject a taken nameid).
        builder.Ignore(x => x.Nameid);

        // Permissions is a read-only view of PermissionGrants (the actor_permissions rows).
        builder.Ignore(x => x.Permissions);
    }
}
