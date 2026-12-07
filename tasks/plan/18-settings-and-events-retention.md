# 18 Settings and event retention

Original: `events_retation_period.txt`. Verdict: valid. The task creates the settings store that plans 19 and 20 use.
The risk is stock correctness, see "Retention and stock".

## Current state

- No settings table or endpoint exists. Retention today is only options: `Maintenance:Outbox` and the idempotency purge
  (`Fargo.Maintenance/Options`, `OutboxPurgeService`, `IdempotencyKeyPurgeService`). These are file-based, process-wide.
- `Fargo.Maintenance` is the place for background cleanup; pattern: `BackgroundService` + `PeriodicTimer` + a command
  handler in Application + `INonAuditedCommand` for system commands.
- Event-tracked stock is the **sum of `item_events`**. Point-in-time queries use events at or before an instant.

## Retention and stock

Deleting old `item_events` of event-tracked articles would change today's stock, because that stock is the sum of the
events. Retention therefore **compacts** them instead of deleting them. Entity-based item events (with `ItemGuid`) are
history only (current state is in `items` and the parent history table), so those are deleted without compaction.

### Compaction

Per event-tracked article, with a cutoff of now minus the retention:

1. Sum the events before the cutoff per container: quantity into the container counts plus, quantity out of it counts
   minus. A movement is minus on its origin and plus on its destination.
2. Write one `OpeningBalance` event per container with a non-zero net: destination = the container, quantity = the
   net, `OccurredAt` = the cutoff, actor = the system actor. A negative net means the stock was already inconsistent:
   write it with the container as origin and log a warning, so the sum stays exact.
3. Delete the compacted events.
4. Events with no container (legacy history from plan 12) and events of containers that no longer exist do not count
   in today's stock; they are deleted without a balance.

Point-in-time inventory before the horizon (the latest cutoff of the article) is no longer exact. The inventory
queries reject such an instant with HTTP 400 that names the horizon.

### Why the event exists must be explicit

- New `ItemEventType.OpeningBalance = 4` (enum is append-only), not a reused `Creation`, so a creation count stays a
  creation count. The inventory SQL already counts every type.
- New table `item_event_compactions`: `Guid`, `ArticleGuid` (FK, cascade), `CompactedThrough` (the cutoff),
  `CompactedEventCount`, `RetentionPeriod` (the setting value used), `PerformedAt`. One row per article per run. It is
  also where the horizon is read from (`max(CompactedThrough)` per article).
- Opening-balance events carry `CompactionGuid` (nullable FK, cascade with the compaction row; null for every other
  type). `ItemEventDto` exposes it plus the compaction (`compactedThrough`, `compactedEventCount`), so a reader sees
  "net of N events before T, compacted by retention". Older compaction rows stay when a later run folds their balance
  into a new one; they are small and show the history of runs.
- CLI and MCP render the type as "opening balance" with the compaction summary. Docs (`docs/concepts/events.md`)
  explain the type, the horizon and what is lost: per-event detail (who moved what, and when) before the horizon.
- Compaction changes no stock, so it publishes no stock-change outbox message (plan 20 must skip this type).

### Concurrency

The risks and how each is closed:

| Risk | Guard |
| --- | --- |
| An event is inserted between summing and deleting, and is deleted without being counted. | Sum and delete in one statement: `WITH deleted AS (DELETE ... WHERE article_guid = @a AND occurred_at < @cutoff RETURNING ...) INSERT ... SELECT ... FROM deleted GROUP BY container`. The balance is computed from exactly the rows deleted. |
| A backdated event (`ItemEventCreateDto.OccurredAt`) lands before the horizon after, or during, a compaction. | Per-article advisory lock: every item-event write (`ItemEventCreateCommand`, supply-order receiving, and any other writer) takes `pg_advisory_xact_lock_shared(ItemEventsLockClass, hash(article))` and rejects `OccurredAt` earlier than the horizon with HTTP 400. Compaction takes the same key with `pg_advisory_xact_lock` (exclusive). Writers do not block each other; compaction waits for in-flight writers and holds new ones only for its own short transaction. |
| Two maintenance instances run at once. | The job takes a session `pg_try_advisory_lock(EventRetentionJobKey)` and skips the run when another instance holds it. The per-article lock and the `DELETE ... RETURNING` keep it correct even without this. |
| A reader sees half a compaction. | One transaction per article. Under MVCC a reader sees all of the old events or the balances plus the compaction row, and both give the same totals. |
| The article is deleted during compaction. | Cascade removes its events; the compaction insert fails on the FK, that article's transaction rolls back and is skipped. Nothing to retry. |
| A run is repeated with the same cutoff. | Balances are dated at the cutoff and the delete is `< cutoff`, so the second run finds nothing and writes nothing. A later cutoff folds the previous balances into new ones. |

Lock keys are constants next to the existing `ContainmentLockKey` and `HierarchyLockKey`. The hash of the article guid
uses the two-int advisory lock form so it cannot collide with those single-key locks.

Retention is **off by default** (null).
## Design: settings

- Table `settings` with typed columns, not a JSON blob, so values are validated and migrated:
  `Key` (enum `SettingKey`, lookup table), `Scope` (`EntityType?` or `EventType?`), `Value` (jsonb restricted by key),
  `UpdatedAt`, `UpdatedByActorGuid` (no FK). Unique `(Key, Scope)`.
  Alternative: one row with a `jsonb` document. Rejected: no per-key history and weaker constraints.
- Keys for this task: `EventRetention` (general, `TimeSpan?`) and `EventRetention` with scope = event type
  (`ItemEvents`, `ArticleEvents`, ...). The effective retention is the scoped value, else the general one, else none.
- API: `GET /settings`, `GET /settings/{key}`, `PUT /settings/{key}` with optional scope. Permissions: `ReadSettings`,
  `EditSettings` (new actions). Command `SettingSetCommand` and audit type per plan 08.
- Safety: minimum retention floor (for example 1 day) validated in Core; changing retention shorter than the current
  oldest event deletes data at the next run, so require a confirmation field `acknowledgeDataLoss = true` when the new
  value would delete existing rows.

## Design: cleanup service

- `EventRetentionService` in `Fargo.Maintenance`, hosted next to `OutboxPurgeService`. Interval option (default 1 hour),
  batch size option, deletes in batches of N rows per transaction using `ExecuteDelete`, ordered by `OccurredAt`,
  logging counts. Uses `TimeProvider`. Handler: `PurgeExpiredEventsCommand : INonAuditedCommand`.
- One run per scope; skip scopes with no retention.
- Entity events cascade-deleted by their entity (plans 10, 16) are not affected.

## Steps

1. Core: `Setting` aggregate, `SettingKey` enum, validation rules.
2. Application: settings commands/queries, `IEventRetentionRepository` (read effective settings, delete batches,
   compact).
3. Infrastructure: configuration, repository, migration.
4. Maintenance: service, options (`Maintenance:EventRetention`), logging (`MaintenanceLog`).
5. API/CLI/MCP: `fargo settings get|set`. Docs: `docs/server/operations.md`, `docs/concepts/events.md`.

## Tests

- Effective retention resolution (scoped over general).
- Purge deletes only older events, honors batch size, never deletes after cutoff (use `FakeTimeProvider`).
- Compaction keeps current inventory identical (property test: inventory before == after, for every container and every
  instant at or after the cutoff, for random event sets including movements and negative nets).
- Compaction records OpeningBalance events with the system actor and a compaction row; a repeated run with the same
  cutoff writes nothing.
- Concurrency (Postgres fixture): a backdated insert racing a compaction is either counted in the balance or rejected
  with 400, never lost; two concurrent runs produce one set of balances; an event write before the horizon is rejected.
- Inventory at an instant before the horizon returns 400.
- Permission and data-loss acknowledgement.

## Depends on

Plans 01, 08, 12 and 13 (so compaction logic sees the final event shape), 14.

## Outcome

Done.

- Settings: table `settings` (`Key`, nullable `Scope` event type, `Value` duration, who and when). One general value
  and one value per scope, enforced by two partial unique indexes. The value is a typed duration column rather than
  jsonb, because every key is a duration today. `GET /settings` (optional `key` filter) and `PUT /settings/{key}`;
  `GET /settings/{key}` was not added, the filter covers it. Permissions `ReadSettings = 57`, `EditSettings = 58`
  (granted to admin only by the migration). Audit type `SettingSet = 802`. CLI `fargo setting list|set`, MCP
  `fargo_settings_list|set`, metadata `setting-keys` and `event-types`.
- Compaction as designed, with `ItemEventType.OpeningBalance = 4` and one `item_event_compactions` row per article
  (updated in place by later runs, with a cumulative count) instead of a `CompactionGuid` on each event: the compaction
  of the article explains every one of its opening balances, and `ItemEventDto.compaction` exposes it.
- Only `ItemEventCreateCommand` takes the shared stock lock (it is now transactional): it is the only writer that can
  back-date. Supply-order receiving dates events now, and the cutoff is always at least one day (the minimum retention)
  behind the clock.
- Maintenance: `EventRetentionService` (plain deletes, then one `CompactArticleStockCommand` per article in its own
  scope and transaction) and options `Maintenance:EventRetention`.
- Not verified: the migration and the Postgres tests (`RetentionPersistenceTests`) were not run, Docker was not
  available.
