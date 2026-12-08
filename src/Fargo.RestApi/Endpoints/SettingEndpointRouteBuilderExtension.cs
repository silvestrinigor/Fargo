using Fargo.RestApi.Versioning;
using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Settings;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.Queries.Settings;
using Fargo.Core.Settings;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

/// <remarks>
/// Run-time settings. Today they are the retention periods read by the maintenance service.
/// </remarks>
public static class SettingEndpointRouteBuilderExtension
{
    public static void MapFargoSetting(this IEndpointRouteBuilder builder)
    {
        var group = builder
        .MapVersionedGroup("Settings", "/settings")
        .RequireAuthorization()
        .WithTags("Settings")
        .RequireRateLimiting("general-authenticated");

        group
        .MapGet("/", GetSettingsAsync)
        .WithName("GetSettings")
        .WithSummary("Gets the settings")
        .WithDescription("Lists the settings that are set, optionally only those of one key. A key with no entry is off. EventRetention can have a general value (no scope) and one value per event type (scope); the scoped value wins. AuditLogRetention takes no scope. Values are durations. Requires the ReadSettings permission.")
        .Produces<IReadOnlyList<SettingDto>>(StatusCodes.Status200OK);

        group
        .MapPut("/{key}", SetSettingAsync)
        .WithName("SetSetting")
        .WithSummary("Sets or clears a setting")
        .WithDescription("Sets the value of a key, for a scope when given, or clears it when the value is null. Retention values are between 1 and 36500 days. When data older than the new value exists, the next retention run deletes it, so acknowledgeDataLoss must be true; stock events of event-tracked articles are compacted into opening balances instead, which keeps the stock but loses the per-event detail. Requires the EditSettings permission. The change is audited.")
        .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<Ok<IReadOnlyList<SettingDto>>> GetSettingsAsync(
        SettingKey? key,
        IQueryHandler<SettingsQuery, IReadOnlyList<SettingDto>> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new SettingsQuery(key), cancellationToken));

    private static async Task<NoContent> SetSettingAsync(
        SettingKey key,
        SettingSetDto request,
        ICommandHandler<SettingSetCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SettingSetCommand(key, request), cancellationToken);

        return TypedResults.NoContent();
    }
}
