using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Settings;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.Queries.Settings;
using Fargo.Core.Settings;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// Run-time system settings: the retention periods read by the maintenance service and the outbox event publication.
/// </remarks>
public static class SettingEndpoints
{
    public static void MapSettingEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapAuthenticatedGroup("System", "/system/settings");

        group.MapGet("/", GetSettingsAsync)
            .WithName("GetSettings")
            .WithSummary("Gets the retention settings")
            .WithDescription("Lists the retention settings that are set, optionally only one key. A key with no entry is off, so the data is kept forever. Values are durations. Requires the ReadSystem permission.")
            .Produces<IReadOnlyList<SettingDto>>(StatusCodes.Status200OK);

        group.MapPut("/audit-log-retention", SetAuditLogRetentionAsync)
            .WithName("SetAuditLogRetention")
            .WithSummary("Sets or clears how long audit logs are kept")
            .WithDescription("Sets the audit-log retention, or clears it when the value is null (kept forever). Between 1 and 36500 days. When audit logs older than the new value exist, the next retention run deletes them, so acknowledgeDataLoss must be true. Requires the EditSystem permission. The change is audited.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPut("/stock-event-retention", SetStockEventRetentionAsync)
            .WithName("SetStockEventRetention")
            .WithSummary("Sets or clears how long stock events are kept")
            .WithDescription("Sets the stock-event retention, or clears it when the value is null (kept forever). Between 1 and 36500 days. Stock events of event-tracked articles older than the value are compacted into opening balances, which keeps the stock but loses the per-event detail, so acknowledgeDataLoss must be true when such events exist. Other kinds of event are not kept on a schedule; they are removed only when their entity is deleted. Requires the EditSystem permission. The change is audited.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/event-publication", GetEventPublicationAsync)
            .WithName("GetEventPublicationSettings")
            .WithSummary("Gets which integration events are published")
            .WithDescription("Lists every integration-event routing key and whether new events of that type are written to the outbox for RabbitMQ and realtime publication. Domain events are always stored. Requires the ReadSystem permission.")
            .Produces<IReadOnlyList<EventPublicationSettingDto>>(StatusCodes.Status200OK);

        group.MapPut("/event-publication/{eventType}", SetEventPublicationAsync)
            .WithName("SetEventPublication")
            .WithSummary("Enables or disables publication of one integration event type")
            .WithDescription("Controls whether future events of one exact routing key are written to the outbox. Disabling publication never removes domain events and does not remove outbox messages already queued. Requires the EditSystem permission. The change is audited.")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<Ok<IReadOnlyList<SettingDto>>> GetSettingsAsync(
        SettingKey? key,
        IQueryHandler<SettingsQuery, IReadOnlyList<SettingDto>> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new SettingsQuery(key), cancellationToken));

    private static async Task<NoContent> SetAuditLogRetentionAsync(
        SettingSetDto request,
        ICommandHandler<SettingSetCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SettingSetCommand(SettingKey.AuditLogRetention, request), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SetStockEventRetentionAsync(
        SettingSetDto request,
        ICommandHandler<SettingSetCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SettingSetCommand(SettingKey.StockEventRetention, request), cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<Ok<IReadOnlyList<EventPublicationSettingDto>>> GetEventPublicationAsync(
        IQueryHandler<EventPublicationSettingsQuery, IReadOnlyList<EventPublicationSettingDto>> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new EventPublicationSettingsQuery(), cancellationToken));

    private static async Task<NoContent> SetEventPublicationAsync(
        string eventType,
        EventPublicationSetDto request,
        ICommandHandler<EventPublicationSetCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new EventPublicationSetCommand(eventType, request), cancellationToken);
        return TypedResults.NoContent();
    }
}
