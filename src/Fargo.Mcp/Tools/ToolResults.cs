using Fargo.Client.Models;
using Microsoft.Kiota.Abstractions.Serialization;

namespace Fargo.Mcp.Tools;

/// <summary>
/// Compact, serialization-friendly projections of the Kiota DTOs. The MCP SDK
/// serializes tool return values to JSON for the model; these records keep the
/// payloads small and stable (only the fields an agent needs), avoiding the
/// generated DTOs' additional-data bags and nested value objects.
/// </summary>
public static class ToolResults
{
    public static ArticleSummary ToSummary(this ArticleDto dto) => new(
        dto.Guid,
        dto.Name,
        dto.Description,
        dto.ArticleType,
        dto.TrackingMode,
        dto.IsActive,
        dto.UnitValueScore,
        dto.ExternalId,
        dto.Partitions?.Where(p => p.HasValue).Select(p => p!.Value).ToArray());

    /// <summary>
    /// From the article list, which carries no partitions.
    /// </summary>
    public static ArticleSummary ToSummary(this ArticleSummaryDto dto) => new(
        dto.Guid,
        dto.Name,
        dto.Description,
        dto.ArticleType,
        dto.TrackingMode,
        dto.IsActive,
        dto.UnitValueScore,
        dto.ExternalId,
        null);

    public static ArticleEventSummary ToSummary(this ArticleEventDto dto) => new(
        dto.Guid,
        dto.ArticleGuid,
        dto.ActorGuid,
        dto.EventType,
        dto.OccurredAt,
        dto.ChangedFields?.Where(f => f is not null).Select(f => f!).ToArray());

    public static UserEventSummary ToSummary(this UserEventDto dto) => new(
        dto.Guid,
        dto.UserGuid,
        dto.ActorGuid,
        dto.EventType,
        dto.OccurredAt,
        dto.ChangedFields?.Where(f => f is not null).Select(f => f!).ToArray());

    public static UserGroupEventSummary ToSummary(this UserGroupEventDto dto) => new(
        dto.Guid,
        dto.UserGroupGuid,
        dto.ActorGuid,
        dto.EventType,
        dto.OccurredAt,
        dto.ChangedFields?.Where(f => f is not null).Select(f => f!).ToArray());

    public static ServiceAccountEventSummary ToSummary(this ServiceAccountEventDto dto) => new(
        dto.Guid,
        dto.ServiceAccountGuid,
        dto.ActorGuid,
        dto.EventType,
        dto.OccurredAt,
        dto.ChangedFields?.Where(f => f is not null).Select(f => f!).ToArray());

    public static PartitionEventSummary ToSummary(this PartitionEventDto dto) => new(
        dto.Guid,
        dto.PartitionGuid,
        dto.ActorGuid,
        dto.EventType,
        dto.OccurredAt,
        dto.ChangedFields?.Where(f => f is not null).Select(f => f!).ToArray());

    public static PartitionSummary ToSummary(this PartitionDto dto) => new(
        dto.Guid,
        dto.Name,
        dto.Description,
        dto.IsGlobalPartition,
        dto.ParentPartitionGuid);

    public static ItemSummary ToSummary(this ItemDto dto) => new(
        dto.Guid,
        dto.ArticleGuid,
        dto.ParentContainerGuid,
        dto.IsFixed,
        dto.Partitions?.Where(p => p.HasValue).Select(p => p!.Value).ToArray(),
        dto.Status,
        dto.ProducedAt,
        dto.ExpiresAt,
        dto.InsideLostContainer == true ? true : null);

    /// <summary>
    /// From the item list, which carries no partitions or lost-container flag.
    /// </summary>
    public static ItemSummary ToSummary(this ItemSummaryDto dto) => new(
        dto.Guid,
        dto.ArticleGuid,
        dto.ParentContainerGuid,
        dto.IsFixed,
        null,
        dto.Status,
        dto.ProducedAt,
        dto.ExpiresAt);

    public static UserSummary ToSummary(this UserDto dto) => new(
        dto.Guid,
        dto.Nameid,
        dto.IsActive,
        dto.IsAdmin);

    public static UserSummary ToSummary(this UserSummaryDto dto) => new(
        dto.Guid,
        dto.Nameid,
        dto.IsActive,
        dto.IsAdmin);

    public static UserGroupSummary ToSummary(this UserGroupDto dto) => new(
        dto.Guid,
        dto.Nameid,
        dto.Description,
        dto.IsActive,
        dto.IsAdminUserGroup,
        dto.ParentUserGroup);

    public static UserGroupSummary ToSummary(this UserGroupSummaryDto dto) => new(
        dto.Guid,
        dto.Nameid,
        dto.Description,
        dto.IsActive,
        dto.IsAdminUserGroup,
        dto.ParentUserGroup);

    public static ServiceAccountSummary ToSummary(this ServiceAccountDto dto) => new(
        dto.Guid,
        dto.ClientId,
        dto.Description,
        dto.IsActive,
        dto.Permissions?.Where(p => p.HasValue).Select(p => p!.Value).ToArray(),
        dto.PartitionAccessGuids?.Where(g => g.HasValue).Select(g => g!.Value).ToArray());

    /// <summary>
    /// From the service account list, which carries no permissions or partition accesses.
    /// </summary>
    public static ServiceAccountSummary ToSummary(this ServiceAccountSummaryDto dto) => new(
        dto.Guid,
        dto.ClientId,
        dto.Description,
        dto.IsActive,
        null,
        null);

    public static ServiceAccountCreatedSummary ToCreatedSummary(this ServiceAccountCreatedDto dto) => new(
        dto.Guid,
        dto.ClientId,
        dto.ClientSecret);

    public static AuditLogSummary ToSummary(this AuditLogDto dto) => new(
        dto.Guid,
        dto.ActorGuid,
        dto.AuditLogType,
        dto.SourceType,
        dto.IpAddress,
        dto.IsLlmRequest,
        dto.OccurredAt,
        dto.Metadata?.AdditionalData is { Count: > 0 } data
            ? data.ToDictionary(kv => kv.Key, kv => UntypedToPlain(kv.Value))
            : null);

    /// <summary>
    /// Converts a Kiota untyped JSON node (how audit metadata values are parsed)
    /// to plain CLR values the MCP serializer renders as ordinary JSON.
    /// </summary>
    private static object? UntypedToPlain(object? value) => value switch
    {
        null or UntypedNull => null,
        UntypedString s => s.GetValue(),
        UntypedBoolean b => b.GetValue(),
        UntypedInteger i => i.GetValue(),
        UntypedLong l => l.GetValue(),
        UntypedDecimal d => d.GetValue(),
        UntypedDouble d => d.GetValue(),
        UntypedFloat f => f.GetValue(),
        UntypedArray array => array.GetValue().Select(UntypedToPlain).ToArray(),
        UntypedObject obj => obj.GetValue().ToDictionary(kv => kv.Key, kv => UntypedToPlain(kv.Value)),
        _ => value.ToString()
    };

    public static ArticleInventorySummary ToSummary(this ArticleInventoryDto dto) => new(
        dto.Active,
        dto.Lost,
        dto.ActiveMass is null ? null : new MassSummary(dto.ActiveMass.Value, dto.ActiveMass.Unit),
        dto.LostMass is null ? null : new MassSummary(dto.LostMass.Value, dto.LostMass.Unit),
        dto.ActiveVolume is null ? null : new VolumeSummary(dto.ActiveVolume.Value, dto.ActiveVolume.Unit),
        dto.LostVolume is null ? null : new VolumeSummary(dto.LostVolume.Value, dto.LostVolume.Unit));

    public static ItemContainerInventorySummary ToSummary(this ItemContainerInventoryDto dto) => new(
        dto.ArticleGuid,
        dto.TotalCount);

    public static ItemEventSummary ToSummary(this ItemEventDto dto) => new(
        dto.Guid,
        dto.ItemGuid,
        dto.ActorGuid,
        dto.EventType,
        dto.OccurredAt,
        dto.FromItemContainerGuid,
        dto.ToItemContainerGuid,
        dto.PreviousBand,
        dto.NewBand,
        dto.UsedMass.ToSummary(),
        dto.MaxMass.ToSummary());

    public static ItemContainerUsageSummary ToSummary(this ItemContainerUsageDto dto) => new(
        dto.ContainerGuid,
        dto.Mass is null
            ? null
            : new ContainerMassUsageSummary(
                dto.Mass.Used.ToSummary(),
                dto.Mass.Maximum.ToSummary(),
                dto.Mass.UtilizationPercentage,
                dto.Mass.Lost.ToSummary()),
        dto.Volume is null
            ? null
            : new ContainerVolumeUsageSummary(
                dto.Volume.Used.ToSummary(),
                dto.Volume.Maximum.ToSummary(),
                dto.Volume.UtilizationPercentage,
                dto.Volume.Lost.ToSummary()),
        dto.ContainsItemsWithoutMass,
        dto.ContainsItemsWithoutVolume,
        dto.CalculatedAt);

    internal static MassSummary? ToSummary(this Mass? mass)
        => mass is null ? null : new MassSummary(mass.Value, mass.Unit);

    internal static VolumeSummary? ToSummary(this Volume? volume)
        => volume is null ? null : new VolumeSummary(volume.Value, volume.Unit);

    public static ItemMovimentSummary ToSummary(this ItemMovimentDto dto) => new(
        dto.MovedToItemContainerGuid,
        dto.OccurredAt);

    public static ArticleItemEventSummary ToSummary(this ArticleItemEventDto dto) => new(
        dto.Guid,
        dto.ArticleGuid,
        dto.ActorGuid,
        dto.EventType,
        dto.OccurredAt,
        dto.ItemGuid,
        dto.Quantity?.Double,
        dto.FromItemContainerGuid,
        dto.ToItemContainerGuid,
        dto.Compaction is { } compaction
            ? new ArticleItemEventCompactionSummary(compaction.CompactedThrough, compaction.CompactedEventCount, compaction.RetentionPeriod, compaction.PerformedAt)
            : null);

    public static SettingSummary ToSummary(this SettingDto dto) => new(dto.Key, dto.Scope, dto.Value, dto.UpdatedAt, dto.UpdatedByActorGuid);
}

public sealed record ArticleSummary(
    Guid? Guid,
    string? Name,
    string? Description,
    int? ArticleType,
    int? TrackingMode,
    bool? IsActive,
    int? UnitValueScore,
    string? ExternalId,
    Guid[]? Partitions);

public sealed record ArticleEventSummary(
    Guid? Guid,
    Guid? ArticleGuid,
    Guid? ActorGuid,
    int? EventType,
    DateTimeOffset? OccurredAt,
    string[]? ChangedFields);

public sealed record UserEventSummary(
    Guid? Guid,
    Guid? UserGuid,
    Guid? ActorGuid,
    int? EventType,
    DateTimeOffset? OccurredAt,
    string[]? ChangedFields);

public sealed record UserGroupEventSummary(
    Guid? Guid,
    Guid? UserGroupGuid,
    Guid? ActorGuid,
    int? EventType,
    DateTimeOffset? OccurredAt,
    string[]? ChangedFields);

public sealed record ServiceAccountEventSummary(
    Guid? Guid,
    Guid? ServiceAccountGuid,
    Guid? ActorGuid,
    int? EventType,
    DateTimeOffset? OccurredAt,
    string[]? ChangedFields);

public sealed record PartitionEventSummary(
    Guid? Guid,
    Guid? PartitionGuid,
    Guid? ActorGuid,
    int? EventType,
    DateTimeOffset? OccurredAt,
    string[]? ChangedFields);

public sealed record PartitionSummary(
    Guid? Guid,
    string? Name,
    string? Description,
    bool? IsGlobalPartition,
    Guid? ParentPartitionGuid);

/// <param name="Status">1 active, 2 lost. A lost item keeps its container but does not count as stock.</param>
/// <param name="ProducedAt">When the unit was produced, if it was given when the item was created.</param>
/// <param name="ExpiresAt">Null when the item does not expire: it has no production date or its article has no shelf life.</param>
/// <param name="InsideLostContainer">True when the item sits inside a lost container, so it does not count as stock even if its own status is active.</param>
public sealed record ItemSummary(
    Guid? Guid,
    Guid? ArticleGuid,
    Guid? ParentContainerGuid,
    bool? IsFixed,
    Guid[]? Partitions,
    int? Status,
    DateTimeOffset? ProducedAt,
    DateTimeOffset? ExpiresAt,
    bool? InsideLostContainer = null);

public sealed record UserSummary(
    Guid? Guid,
    string? Nameid,
    bool? IsActive,
    bool? IsAdmin);

public sealed record ServiceAccountSummary(
    Guid? Guid,
    string? ClientId,
    string? Description,
    bool? IsActive,
    int[]? Permissions,
    Guid[]? PartitionAccessGuids);

/// <summary>
/// Result of creating a service account or rotating its secret. Carries the
/// plain client secret, which the server reveals only this once.
/// </summary>
public sealed record ServiceAccountCreatedSummary(
    Guid? Guid,
    string? ClientId,
    string? ClientSecret);

public sealed record UserGroupSummary(
    Guid? Guid,
    string? Nameid,
    string? Description,
    bool? IsActive,
    bool? IsAdminUserGroup,
    Guid? ParentUserGroup);

public sealed record AuditLogSummary(
    Guid? Guid,
    Guid? ActorGuid,
    int? AuditLogType,
    int? SourceType,
    string? IpAddress,
    bool? IsLlmRequest,
    DateTimeOffset? OccurredAt,
    IReadOnlyDictionary<string, object?>? Metadata);

/// <param name="Active">Active stock. Lost items and items inside a lost container are not counted.</param>
/// <param name="Lost">Stock that counts as lost: lost items, lost event-tracked stock, and everything inside a lost container below the queried scope.</param>
/// <param name="ActiveMass">Active stock times the mass of the article. Null when the article has no mass.</param>
/// <param name="ActiveVolume">Active stock times the volume of the article. Null when the article has no volume.</param>
public sealed record ArticleInventorySummary(
    double? Active,
    double? Lost,
    MassSummary? ActiveMass,
    MassSummary? LostMass,
    VolumeSummary? ActiveVolume,
    VolumeSummary? LostVolume);

public sealed record ItemContainerInventorySummary(
    Guid? ArticleGuid,
    double? TotalCount);

/// <param name="FromItemContainerGuid">The container the item left, for a moved or lost event. Null when it was loose.</param>
/// <param name="ToItemContainerGuid">The container the item entered, for a created, moved or found event. Null when it is loose.</param>
/// <param name="PreviousBand">The capacity band before, see the metadata catalog 'capacity-bands'.</param>
/// <param name="NewBand">The capacity band after.</param>
public sealed record ItemEventSummary(
    Guid? Guid,
    Guid? ItemGuid,
    Guid? ActorGuid,
    int? EventType,
    DateTimeOffset? OccurredAt,
    Guid? FromItemContainerGuid,
    Guid? ToItemContainerGuid,
    int? PreviousBand,
    int? NewBand,
    MassSummary? UsedMass,
    MassSummary? MaxMass);

/// <param name="Volume">
/// The volume used by what is directly inside the container, against its maximum volume.
/// </param>
/// <param name="ContainsItemsWithoutMass">
/// Whether something inside the container has no known mass and counts as zero, so the used mass is a lower bound.
/// </param>
/// <param name="ContainsItemsWithoutVolume">
/// Whether something directly inside the container has no volume and counts as zero, so the used volume is a lower
/// bound.
/// </param>
public sealed record ItemContainerUsageSummary(
    Guid? ContainerGuid,
    ContainerMassUsageSummary? Mass,
    ContainerVolumeUsageSummary? Volume,
    bool? ContainsItemsWithoutMass,
    bool? ContainsItemsWithoutVolume,
    DateTimeOffset? CalculatedAt);

/// <param name="Maximum">Null when the container has no maximum mass.</param>
/// <param name="UtilizationPercentage">Above 100 when over the maximum. Null without a maximum.</param>
public sealed record ContainerMassUsageSummary(
    MassSummary? Used,
    MassSummary? Maximum,
    double? UtilizationPercentage,
    MassSummary? Lost = null);

/// <param name="Maximum">Null when the container has no maximum volume.</param>
/// <param name="UtilizationPercentage">Above 100 when over the maximum. Null without a maximum.</param>
public sealed record ContainerVolumeUsageSummary(
    VolumeSummary? Used,
    VolumeSummary? Maximum,
    double? UtilizationPercentage,
    VolumeSummary? Lost = null);

public sealed record MassSummary(
    double? Value,
    string? Unit);

public sealed record VolumeSummary(
    double? Value,
    string? Unit);

public sealed record ItemMovimentSummary(
    Guid? MovedToItemContainerGuid,
    DateTimeOffset? OccurredAt);

public sealed record ArticleItemEventSummary(
    Guid? Guid,
    Guid? ArticleGuid,
    Guid? ActorGuid,
    int? EventType,
    DateTimeOffset? OccurredAt,
    Guid? ItemGuid,
    double? Quantity,
    Guid? FromItemContainerGuid,
    Guid? ToItemContainerGuid,
    ArticleItemEventCompactionSummary? Compaction);

/// <summary>
/// Why an opening balance exists: event retention replaced the older stock events of the article with it.
/// </summary>
public sealed record ArticleItemEventCompactionSummary(
    DateTimeOffset? CompactedThrough,
    long? CompactedEventCount,
    string? RetentionPeriod,
    DateTimeOffset? PerformedAt);

public sealed record SettingSummary(
    int? Key,
    int? Scope,
    string? Value,
    DateTimeOffset? UpdatedAt,
    Guid? UpdatedByActorGuid);
