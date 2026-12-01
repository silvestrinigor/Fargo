using Fargo.Client;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class AuditLogTools
{
    [McpServerTool(Name = "fargo_auditlogs_list")]
    [Description("List audit log entries, newest first by default, optionally filtered by actor and time period. Requires the ReadAuditLogs permission. Audit logs belong to the actor that executed the command and are deleted with it.")]
    public static async Task<ListResult<AuditLogSummary>> ListAuditLogsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of audit log entries to return per page.")] int? limit = null,
        [Description("Only return entries for the actor with this GUID.")] Guid? actorGuid = null,
        [Description("Only return entries for this actor type id (see fargo_metadata_get, catalog 'actor-types').")] int? actorType = null,
        [Description("Only return entries of this audit log type id; there is one per command (see fargo_metadata_get, catalog 'audit-log-types').")] int? auditLogType = null,
        [Description("Only return entries from this source type id (see fargo_metadata_get, catalog 'audit-source-types').")] int? sourceType = null,
        [Description("Only return entries that occurred at or after this UTC timestamp (ISO 8601).")] DateTimeOffset? periodStart = null,
        [Description("Only return entries that occurred at or before this UTC timestamp (ISO 8601).")] DateTimeOffset? periodEnd = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. occurredat, -actorguid). Fields: occurredat, actorguid, auditlogtype. Default: -occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.AuditLogs.GetAsync(request =>
        {
            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }

            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }

            if (actorGuid.HasValue)
            {
                request.QueryParameters.ActorGuid = actorGuid.Value;
            }

            if (actorType.HasValue)
            {
                request.QueryParameters.ActorType = actorType.Value;
            }

            if (auditLogType.HasValue)
            {
                request.QueryParameters.AuditLogType = auditLogType.Value;
            }

            if (sourceType.HasValue)
            {
                request.QueryParameters.SourceType = sourceType.Value;
            }

            if (periodStart.HasValue)
            {
                request.QueryParameters.PeriodStart = periodStart.Value;
            }

            if (periodEnd.HasValue)
            {
                request.QueryParameters.PeriodEnd = periodEnd.Value;
            }
        }, cancellationToken);

        return ListResult<AuditLogSummary>.From(
            result?.Items?.Select(a => a.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_auditlogs_get")]
    [Description("Get a single audit log entry by its GUID. Requires the ReadAuditLogs permission.")]
    public static async Task<AuditLogSummary?> GetAuditLogAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the audit log entry.")] Guid auditLogGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var entry = await client.V1.AuditLogs[auditLogGuid].GetAsync(cancellationToken: cancellationToken);

        return entry?.ToSummary();
    }
}
