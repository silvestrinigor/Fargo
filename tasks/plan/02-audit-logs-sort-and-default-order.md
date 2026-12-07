# 02 Audit log query: sort parameter and default descending order

Originals: `audit_logs_query_order_by_descending_by_default.txt`, `audit_logs_query_should_have_sort_param_option.txt`.
Verdict: valid, merged because both change the same query.

## Current state

- `AuditLogsQuery` (`Application/Queries/Audits`) has no `Sort`. The repository method is
  `GetManyInfoOrderedByOccurredAtAsync`, ascending.
- Other list queries (`ArticlesQuery`, `ItemsQuery`, `UsersQuery`, ...) take `Sort? sort`, validate the field against a
  per-aggregate whitelist and throw `InvalidSortFieldFargoApplicationException`. See `ArticleRepository` and
  `QueryableExtensions.cs` for the pattern.
- `ItemEventsQuery` has the same gap (also ascending). Fix it in the same change; plan 16 reuses it.

## Plan

1. Add `Sort? Sort = null` to `AuditLogsQuery` and `ItemEventsQuery`.
2. Rename the repository methods to `GetManyInfoAsync(..., Sort? sort, ...)`.
3. In `AuditLogRepository` use the same whitelist helper as the other repositories. Allowed fields: `occurredat`
   (default, descending), `actorguid`, `auditlogtype`. Tie-break on `Guid` so paging is stable.
4. Endpoint `GET /audit-logs`: add `[FromQuery] Sort? sort`, document the allowed fields in `WithDescription`.
5. Clients: regenerate Kiota; add `--sort` to `fargo audit list` and the `sort` argument to the MCP audit tool.
6. Docs: `docs/cli/reference/audit.md`, `docs/concepts/audit-logs.md`, REST reference.

## Tests

- Default order is newest first.
- `sort=occurredat` ascending, `sort=-actorguid`, unknown field returns the invalid-sort error (HTTP 400).
- Pages do not overlap when several rows share `OccurredAt`.

## Depends on

Plan 03 shows the applied sort in the response; do 02 first so there is a sort to show.
