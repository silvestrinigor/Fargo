using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ServiceAccountEventConfiguration : IEntityTypeConfiguration<ServiceAccountEvent>
{
    public void Configure(EntityTypeBuilder<ServiceAccountEvent> builder)
    {
        builder.ToTable("service_account_events");

        builder.HasIndex(x => x.ServiceAccountGuid);

        // A service account event belongs to its service account: deleting the service account deletes its events.
        builder
        .HasOne(x => x.TargetActor)
        .WithMany()
        .HasForeignKey(x => x.ServiceAccountGuid)
        .OnDelete(DeleteBehavior.Cascade);

        // A primitive collection: a text[] column in PostgreSQL.
        builder.Property(x => x.ChangedFields).HasColumnType("text[]");
    }
}
