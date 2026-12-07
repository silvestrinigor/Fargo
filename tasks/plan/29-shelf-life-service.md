# 29 Shelf-life expiry service

Original: `new_shelflife_service.txt`. Verdict: valid, but blocked because items have no date to count from.

## Current state

- `Article.ShelfLife` (`TimeSpan?`) exists, stored as ticks (`TimeSpanTicksConverter`).
- `Item` and `Entity` have no creation timestamp. The only creation time is the `Creation` `ItemEvent.OccurredAt`, which can be
  back-dated and will be removed by retention (plan 18).
- Event-tracked stock has no per-unit expiry; the task skips it.

## Plan

1. **Add `Item.CreatedAt`** (`DateTimeOffset`, set from `TimeProvider` in `ItemCreateCommand` and supply order receive).
   Migration backfills from the item's creation event, else from the temporal history's first row, else the migration time.
   Document that old items may have an approximate date.
2. Optional expiry override: do not add `ExpiresAt` now. Compute expiry as `CreatedAt + Article.ShelfLife`. If the owner
   later needs lots (FEATURE-GAPS GAP-04), that adds a real expiry date. Keep the calculation in one Core method
   `Item.GetExpirationDate()` so it can change in one place.
3. **Persistence of the result.** To report an expiry once and not on every run, add `Item.ExpiredNotifiedAt`
   (nullable) set by the service. Index `(expires_at)` is not possible for a computed value across two tables; query
   with a join: `items` JOIN `articles` WHERE `shelf_life IS NOT NULL AND created_at + shelf_life < now AND
   expired_notified_at IS NULL AND status = Active`. Add a partial index on `articles(shelf_life) WHERE shelf_life IS NOT NULL`.
   If volume is high, store `ExpiresAt` on `Item` at creation and when `ShelfLife` changes (an article edit must update
   its items; a bulk update). Start with the join.
4. **Service** in `Fargo.Maintenance` (`ShelfLifeService`): runs periodically (option, default 10 minutes), processes in
   batches, for each expired entity-tracked item: sets `ExpiredNotifiedAt`, records an `ItemExpired` event, which
   (plan 20) writes the outbox message `item.expired`. Actor is the system actor. Command
   `ItemExpireBatchCommand : INonAuditedCommand`.
   - New `ItemEventType.Expired = 7` (4 is the opening balance, 5 and 6 are lost and found), and the event is an item event (same table), no movement.
   - Lost items are skipped (plan 28). Event-tracked items are skipped, as requested.
5. **Endpoint** `GET /items/expired` (paged, `Sort`, optional `articleGuid`, `asOf`), computed live, not from the event,
   so it works even with the service stopped. Requires `ReadItem` (plan 04) and partition filter. Also useful: an
   `expiringBefore` filter, since "will expire in 7 days" is the practical need.
6. Changing an article's `ShelfLife` after items exist: define the rule (applies to all items from `CreatedAt`; items
   already notified stay notified). Document.
7. Clients, CLI `fargo item expired`, MCP, docs (`docs/concepts/articles-and-items.md`, `docs/server/operations.md`).

## Tests

- Expiry math with `FakeTimeProvider`. Service marks once, not twice (restart safe).
- Skips lost, skips event-tracked, handles `ShelfLife` null.
- Endpoint filters and paging.

## Depends on

Plans 01, 14, 20, 28. Reuses the maintenance service pattern of plan 25.

## Outcome

Done, with a different start date from the one planned, decided with the owner:

- **No `CreatedAt`.** The date shelf life counts from is `Item.ProducedAt`, **optional** and given when the item is created (`ItemCreateDto.ProducedAt`, CLI `--produced-at`, MCP `producedAt`). It is the production date of the unit, not the time it is created in the system. There is no setter afterwards, and no backfill: items without it, including every existing one and the ones created by receiving a supply order, **never expire**. A date in the future is rejected, with 5 minutes of tolerance. ``ProducedNow`` (CLI ``--produced-now``, MCP ``producedNow``) says the unit was produced when the item is created: the date is then the server instant of the creation, the same as the creation event, and it cannot be combined with ``ProducedAt``. The creation event stores the same date (`item_events.produced_at`, also in the `item.created` message) as a record of what was given; the item holds the value that counts, because event retention deletes the events of entity-tracked items.
- **Stored expiry.** `Item.ExpiresAt` is stored (`produced_at + shelf life`) instead of computed by a join, so it can be filtered, sorted and indexed. A trigger on `articles.shelf_life` (`ItemExpiryTriggerMigrationExtensions`) moves it for the items of an article when the shelf life changes, or clears it when removed. `Item.ExpiredNotifiedAt` marks the items already reported, and those stay reported.
- **No `/items/expired`.** `GET /v1/items?expiresBefore=<instant>` (inclusive) lists the expiring items, `sort=expiresat` orders them, and the item has `producedAt` and `expiresAt`. It combines with `status`. CLI `fargo item list --expires-before`, MCP `expiresBefore`. It is computed from the items, so it works with the service stopped.
- **Service.** `ShelfLifeService` (options `Maintenance:ShelfLife`, default every 10 minutes, 500 per batch) runs `ItemExpireBatchCommand`: it takes the active, due, unreported items with `FOR UPDATE SKIP LOCKED`, marks them and records `ItemEventType.Expired = 7` in the same transaction. The event is caused by the system actor, has no containers, and is dated at the instant the shelf life ended (`ExpiresAt`), not at the run. It is published as `item.expired`. Lost items are skipped, and event-tracked stock has no items.
