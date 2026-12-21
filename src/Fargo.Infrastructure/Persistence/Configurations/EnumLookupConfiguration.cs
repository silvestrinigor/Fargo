using Fargo.Application.Inbox;
using Fargo.Core.Audits;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;
using Fargo.Core.Settings;
using Fargo.Core.Units;
using Fargo.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the reference table of every enum that is stored in the database and the foreign keys that point at them.
/// </summary>
internal static class EnumLookupConfiguration
{
    public const int NameMaxLength = 100;

    public static ModelBuilder ApplyEnumLookups(this ModelBuilder modelBuilder)
    {
        modelBuilder
        .HasEnumLookup<EntityType>("entity_types")
        .HasEnumLookup<EventType>("event_types")
        .HasEnumLookup<ItemStatus>("item_status_types")
        .HasEnumLookup<ArticleEventType>("article_event_types")
        .HasEnumLookup<UserEventType>("user_event_types")
        .HasEnumLookup<UserGroupEventType>("user_group_event_types")
        .HasEnumLookup<ServiceAccountEventType>("service_account_event_types")
        .HasEnumLookup<PartitionEventType>("partition_event_types")
        .HasEnumLookup<ItemEventType>("item_event_types")
        .HasEnumLookup<StockEventType>("stock_event_types")
        .HasEnumLookup<CapacityBand>("capacity_bands")
        .HasEnumLookup<StockEffect>("stock_effects")
        .HasEnumLookup<ActorType>("actor_types")
        .HasEnumLookup<ArticleType>("article_types")
        .HasEnumLookup<ArticleTrackingMode>("article_tracking_modes")
        .HasEnumLookup<SupplyOrderStatus>("supply_order_statuses")
        .HasEnumLookup<AuditLogType>("audit_log_types")
        .HasEnumLookup<AuditSourceType>("audit_source_types")
        .HasEnumLookup<InboxMessageStatus>("inbox_message_statuses")
        .HasEnumLookup<SettingKey>("setting_keys")
        .HasEnumLookup<MassUnitType>("unit_mass_types")
        .HasEnumLookup<LengthUnitType>("unit_length_types")
        .HasEnumLookup<VolumeUnitType>("unit_volume_types")
        .HasEnumLookup<ActionType>("action_types")
        .HasEnumLookup<PartitionAccessType>("partition_access_types");

        modelBuilder.Entity<Entity>().HasEnumForeignKey(x => x.EntityType);

        modelBuilder.Entity<Event>().HasEnumForeignKey(x => x.EventType);


        modelBuilder.Entity<Item>().HasEnumForeignKey(x => x.Status);

        modelBuilder.Entity<ArticleEvent>().HasEnumForeignKey(x => x.ArticleEventType);

        modelBuilder.Entity<UserEvent>().HasEnumForeignKey(x => x.UserEventType);

        modelBuilder.Entity<UserGroupEvent>().HasEnumForeignKey(x => x.UserGroupEventType);

        modelBuilder.Entity<ServiceAccountEvent>().HasEnumForeignKey(x => x.ServiceAccountEventType);

        modelBuilder.Entity<PartitionEvent>().HasEnumForeignKey(x => x.PartitionEventType);

        modelBuilder.Entity<ItemEvent>().HasEnumForeignKey(x => x.ItemEventType);

        modelBuilder.Entity<ItemEvent>().HasOptionalEnumForeignKey(x => x.PreviousBand);

        modelBuilder.Entity<ItemEvent>().HasOptionalEnumForeignKey(x => x.NewBand);

        modelBuilder.Entity<StockEvent>().HasEnumForeignKey(x => x.StockEventType);

        modelBuilder.Entity<StockEvent>().HasEnumForeignKey(x => x.StockEffect);

        modelBuilder.Entity<ItemContainerMetrics>().HasEnumForeignKey(x => x.LastReportedBand);

        modelBuilder.Entity<Actor>().HasEnumForeignKey(x => x.ActorType);

        modelBuilder.Entity<AuditLog>().HasEnumForeignKey(x => x.AuditLogType);

        modelBuilder.Entity<AuditLog>().HasEnumForeignKey(x => x.SourceType);

        modelBuilder.Entity<Article>().HasEnumForeignKey(x => x.ArticleType);

        modelBuilder.Entity<Article>().HasEnumForeignKey(x => x.TrackingMode);

        modelBuilder.Entity<SupplyOrder>().HasEnumForeignKey(x => x.Status);

        modelBuilder.Entity<ActorPermission>().HasEnumForeignKey(x => x.ActionType);

        modelBuilder.Entity<UserGroupPermission>().HasEnumForeignKey(x => x.ActionType);

        modelBuilder.Entity<ActorPartitionAccess>().HasEnumForeignKey(x => x.AccessType);

        modelBuilder.Entity<UserGroupPartitionAccess>().HasEnumForeignKey(x => x.AccessType);

        modelBuilder.Entity<Setting>().HasEnumForeignKey(x => x.Key);

        modelBuilder.Entity<InboxMessage>().HasEnumForeignKey(x => x.Status);

        return modelBuilder;
    }

    private static ModelBuilder HasEnumLookup<TEnum>(this ModelBuilder modelBuilder, string tableName)
        where TEnum : struct, Enum
    {
        modelBuilder.Entity<EnumLookup<TEnum>>(builder =>
        {
            builder.ToTable(tableName);

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id).ValueGeneratedNever();

            builder.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();

            builder.HasIndex(x => x.Name).IsUnique();

            builder.HasData(Enum.GetValues<TEnum>().Select(value => new EnumLookup<TEnum>
            {
                Id = value,
                Name = value.ToString(),
            }));
        });

        return modelBuilder;
    }
}
