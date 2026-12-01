# 10 Events belong to their entity

Original: `event_are_entity_related.txt`. Verdict: valid. The rename needs your decision (see README).

## Current state

- `ItemEvent` has `ArticleGuid` with FK `Article`, `DeleteBehavior.Restrict` (`ItemEventConfiguration`). So an article
  with events cannot be deleted. The rule "deleting the entity deletes its events" is not implemented.
- `ItemGuid` is deliberately not a FK, so an item's events survive the item (including its own deletion event).
  Therefore an item event is owned by the **article**, not by the item.
- Route is `/item/events` (not `/items/events`). Read access: `ReadItemEvents` permission plus access to the article's
  partitions (`ItemEventsQueryHandler`). Entity-based access is already right.
- Event base table `events` (TPT), `EventType` enum has only `Item = 0`.

## Decision

Keep the type name `ItemEvent`. It records what happened to items. Rename only the route to `/item-events`, which
matches `/article-events`, `/user-events` of plan 16 and 17. Renaming to "article item events" makes the
entity-tracked case (events about one item) read wrong. If you still want the task's name, the work is mechanical:
rename the class, table, DTOs, route, CLI group and docs.

## Plan

1. Route: `/item/events` -> `/item-events`. Keep the old path for one release as a redirect (`308`) or `Obsolete`
   mapping, since clients and the CLI use it. This is a breaking change if you drop it.
2. Change the FK to `Article` in `ItemEventConfiguration` to `DeleteBehavior.Cascade`. Migration alters the
   constraint. This is plan 11's core; do both in one migration.
3. Document the rule in `docs/concepts/articles-and-items.md` and `docs/server/domain-model.md`: events are owned by
   an entity; deleting the entity deletes them; deleting an item does not.
4. Verify other event owners when added (plans 16 and 17) follow the same rule, and write a shared convention note
   in `docs/server/domain-model.md`.
5. Update the CLI group (`fargo item event ...` keeps working; add the route to the Kiota client), MCP tool names
   unchanged.

## Tests

- Delete an article with events (event-tracked): events disappear.
- Delete an item: its events remain.
- Access: actor without access to the article's partitions gets none of its events.

## Depends on

Plan 05. Blocks plans 11, 16, 17.
