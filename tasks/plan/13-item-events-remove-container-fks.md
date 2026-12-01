# 13 Remove the container foreign keys and the `*NoContainer` flags from item events

Original: `remove_item_events_from_to_container_relation.txt`. Verdict: valid, after plan 12.

## Current state

- `ItemEventConfiguration` maps `FromItemContainer` and `ToItemContainer` navigations with `DeleteBehavior.SetNull`.
- `ItemEvent` has `FromItemContainerGuid`, `ToItemContainerGuid`, nullable navigations, and `FromNoContainer`/
  `ToNoContainer` to tell "never had one" from "was deleted" (SetNull).
- `NewContainedItemDeletedEvent` exists only to avoid referencing a container that is being deleted. After this
  task it can use the container guid like the others.
- Usages: `ItemEvent.cs`, `ItemEventDto`, `ItemMovimentDto`, `ItemRepository` (~line 328, 400-515 SQL), CLI
  (`ItemMovimentsCommand`, `ListItemEventsCommand`, `MoveItemEventCommand`), MCP (`ItemTools`, `ToolResults`).

## Plan

1. Core: delete the navigation properties `FromItemContainer`, `ToItemContainer`, `FromNoContainer`, `ToNoContainer`.
   Keep the guids as plain values. A null guid now means "no origin" (creation) or "no destination" (deletion), which
   plan 12 makes the only meaning. For entity items with no parent, null remains valid.
2. The factories take guids, not `Item` objects, for the container parameters. This also removes the need to load a
   container to record an event, but keep the existence and "is a container article" validation in the handler
   (`ResolveContainerAsync`).
3. EF: remove both `HasOne` mappings; keep indexes on `FromItemContainerGuid` and `ToItemContainerGuid` (the inventory and
   moviment queries filter by them). Migration drops the two FK constraints and the two boolean columns.
   Data check before dropping the flags: where `from_no_container = false AND from_item_container_guid IS NULL` (the
   container was deleted), the guid is already lost; leave null. Document that old rows of deleted containers cannot
   be recovered.
4. SQL in `ItemRepository`: remove joins to `items` for containers and any use of the flags.
5. DTOs: drop `fromNoContainer`/`toNoContainer` from `ItemEventDto` and `ItemMovimentDto`. Breaking change; regenerate
   the client; update CLI rendering and MCP formatting.
6. Dangling guids are now expected. A deleted container's guid stays in old events. Queries that show a container
   (location history) must tolerate a guid with no matching item.
7. Docs: `docs/server/persistence.md`, `docs/concepts/articles-and-items.md`.

## Tests

- Deleting a container leaves its events with the same guid.
- Point-in-time inventory unchanged by the migration on a seeded database.
- DTO contract tests updated.

## Depends on

Plan 12.
