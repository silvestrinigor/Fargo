# 03 Return sort information in `PagedResult`

Original: `paged_result_should_have_sort_information.txt`. Verdict: valid, small, breaking for client models.

## Current state

`PagedResult<T>(Items, TotalCount, Page, Limit)` in `Application/Common/Paging/PagedResult.cs`. `Sort(Field, Direction)`
is a separate record. Handlers receive the page request in `Pagination` and the sort separately.

## Plan

1. Add `Sort? Sort` to `PagedResult<T>` (nullable, last parameter, so existing constructions keep compiling with
   a default of `null`). Serialize as `{ "field": "occurredat", "direction": "Descending" }`.
2. Repositories return the effective sort, including the default when the caller sent none. Change the shared
   helper in `QueryableExtensions.cs` so it returns the `Sort` it applied; every list repository passes it into
   `PagedResult`.
3. List endpoints that have no sort yet (item events, audit logs after plan 02, supply orders) report their default.
4. Check `SortDirection` serializes as a string in OpenAPI (`FargoOpenApiSchemaTransformers`).
5. Regenerate the client. Update CLI table/JSON output (`Fargo.Cli/Output`) to show `sort` in `--json` and in the
   footer line, and the MCP `ToolResults` formatting.
6. Docs: `docs/web-api` paging section, CLI reference, MCP overview.

## Tests

- Each repository test asserts the sort in the result for explicit and default sort.
- JSON contract test for `PagedResult` shape.

## Depends on

Plan 02.
