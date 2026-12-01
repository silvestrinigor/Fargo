# 05 Item events are append-only

Original: `item_events_append_only.txt`. Verdict: already true in the API; verify, lock it with tests, document.

## Current state

- `ItemEventEndpointRouteBuilderExtension` maps only `GET /item/events` and `POST /item/events`. There is no update or
  delete route, command or repository `Remove`.
- The CLI has `fargo item event delete` (`DeleteItemEventCommand`) and MCP has `fargo_item_events_delete`. They record a
  *deletion event* (stock left). The name reads as "delete an event", which is the confusion behind this task.

## Plan

1. Confirm `IItemEventRepository` exposes only `Add` and queries. Do not add a `Remove`.
2. Reword the CLI command description and MCP tool description: "Record that stock left (a deletion event). Events
   themselves are never edited or deleted." Keep the command names (renaming breaks scripts).
3. Add an architecture test in `Fargo.Application.Tests` (reflection or `NetArchTest`): `IItemEventRepository` has no
   `Remove`/`Update` method, and no `ItemEvent` property has a public setter (they are `private init` today).
4. Database guard (optional, recommended): a trigger or revoke of UPDATE/DELETE is not possible while FK
   `SetNull` rules exist, so add it after plan 13. Cascading deletes of an article (plan 11) must still work, so use a
   trigger that blocks UPDATE only.
5. Docs: `docs/concepts/articles-and-items.md`, a short "events are append-only" paragraph. Plan 10 builds on this.

## Tests

The architecture test above, plus the OpenAPI document contains no `DELETE` or `PUT` under the item events path.

## Depends on

Nothing.
