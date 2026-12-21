using Fargo.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class EventPublicationSettingConfiguration : IEntityTypeConfiguration<EventPublicationSetting>
{
    public void Configure(EntityTypeBuilder<EventPublicationSetting> builder)
    {
        builder.ToTable("event_publication_settings");
        builder.HasKey(x => x.EventType);
        builder.Property(x => x.EventType).HasMaxLength(EventPublicationSetting.EventTypeMaxLength);
    }
}
