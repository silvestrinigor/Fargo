# 25 Container usage information

Original: `container_usage_information.txt`. Verdict: valid. The design is simplified (see "Changes to the task").

## Task summary

Query the mass used and the max mass of a container, including nested items and event-tracked stock, plus a flag when
some contents have no known mass. Keep a cached per-container figure, a work queue that marks containers needing a
recalculation, and a maintenance service that recalculates (periodically and on demand).

## Current state

- `ItemContainerInventoryByGuidQuery` returns per-article counts for a container (`GET /items/{guid}/inventory`),
  including point-in-time and event-based variants (SQL in `ItemRepository`).
- Mass is stored as jsonb (plan 22 fixes this). Hierarchy reads: `IItemRepository.GetContainedDescendantGuidsAsync`.
- No capacity enforcement (plan 24) and no metrics table.

## Changes to the task

- **Name:** table `item_container_metrics` (1:1 with the container item), columns
  `ContainerGuid` (PK/FK cascade to `items`), `DirectContainedMass` (grams, double), `HasChildrenWithoutKnownMass` (bool),
  `CalculatedAt`, `Version`. The task's "estimated child contained mass" becomes `DirectContainedMass`. It is not part
  of `ItemDto`.
- **Work queue:** use one table `item_container_metrics_dirty` (`ContainerGuid` PK, `MarkedAt`) with an upsert
  (`INSERT ... ON CONFLICT DO NOTHING`) instead of a task table with statuses. The maintenance service takes rows with
  `DELETE ... RETURNING` in batches (`FOR UPDATE SKIP LOCKED`) so multiple instances do not conflict. A row that
  reappears while processing triggers another pass, which is the desired behavior.
- **Marking:** a save-changes interceptor, like the outbox one, marks the old and new parent when an `Item`'s
  `ParentItemContainerGuid` changes, when an item is added or deleted, when an event for event-tracked stock is
  added (container from/to guid), and when an article mass changes (mark all containers holding it, batched).
  Interceptor beats editing each handler because every path already goes through `SaveChanges`.

## Calculation

`DirectContainedMass` = sum over direct entity items of `article.mass_in_grams` + for direct event-tracked stock
`net quantity * article.mass_in_grams` (net from events, per article) + the direct children that are containers do **not**
include their own contents here (task: "not all recursive items"). `HasChildrenWithoutKnownMass` is true when any
direct child article has no mass.
Query-time total = `DirectContainedMass` of the container plus the totals of descendant containers (one recursive CTE
over `items.parent_item_container_guid` joined to the metrics table). Lost items are excluded once plan 28 exists.
The response flag `containsItemsWithoutMass` is the OR across the subtree.

## Plan

1. Plans 22 and 24 first (grams, enforcement).
2. Core: `ItemContainerMetrics` entity + rules. Application: `ItemContainerUsageQuery` handler.
3. Endpoint `GET /items/{guid}/capacity`. Task suggests a better name if there is one: `/items/{guid}/usage`
   is clearer because it will also report area and volume later. Response (extensible):
   ```json
   { "containerGuid": "...", "mass": { "used": 1250.5, "maximum": 2000.0, "unit": 2, "utilizationPercentage": 62.5 },
     "containsItemsWithoutMass": false, "calculatedAt": "..." }
   ```
   `maximum` and `utilizationPercentage` are null when the container has no `MaxMass`. Require the item to be a container
   (404/400 otherwise) and partition access.
4. Maintenance: `ContainerMetricsService` in `Fargo.Maintenance` with two loops: dirty-queue drain every few seconds
   and a full reconciliation every N hours that rebuilds all rows and heals drift. Options in
   `Maintenance:ContainerMetrics`. Staleness: the endpoint reads the cached value and returns `calculatedAt`; do not
   compute inline, but recompute inline for a single container if the dirty row exists (small, bounded) so reads right
   after a write are correct.
5. Migration creates both tables, backfills metrics once.
6. Plan 24's check then reads `DirectContainedMass` + subtree instead of recomputing.
7. Clients (Kiota, CLI `fargo item usage <guid>`, MCP tool), docs.

## Tests

- Nested containers, event stock, unknown mass flag, container without max.
- Interceptor marks old and new parent on move, and on delete.
- Reconciliation repairs a manually corrupted row.
- Concurrency: two services draining the queue do not process the same row twice.

## Depends on

Plans 22 and 24. Blocks plan 26.

## Outcome

Done, with these differences from the design above:

- **Triggers instead of an interceptor.** Row triggers on items, item_events and rticles (ContainerMetricsTriggerMigrationExtensions) write the marks in the transaction of the change. An interceptor would miss the items a database cascade deletes with their container, events deleted by retention, and raw SQL.
- **Backfill by marking.** The migration marks every existing container in item_container_metrics_dirty; the maintenance service calculates the figures. Reads calculate a marked container on the spot meanwhile.
- **UnknownMassCount (int) instead of HasChildrenWithoutKnownMass (bool)**, so plan 24's error message keeps its count. The API still exposes containsItemsWithoutMass.
- **No Version column.** A stale write cannot win: a change that commits after a calculation marks the container again.
- **Reconciliation** recalculates every container in guid batches (ReconcileContainerMetricsCommand) instead of marking them all, so reads keep using the stored figures. It does not run at startup.
- **Reads** (GetContainerContentsAsync) use one recursive query over the stored figures; marked or missing ones are calculated inline in one batched statement and not stored.
- Endpoint GET /v1/items/{guid}/usage, CLI argo item usage, MCP argo_items_get_usage. used is in the unit of the maximum (kilograms without one).
- Plan 24's check now uses the stored figures and counts nested contents.
- Area and volume are not part of this plan (plan 27).
