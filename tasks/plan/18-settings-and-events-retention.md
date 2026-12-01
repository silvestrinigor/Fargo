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

Deleting old `item_events` of event-tracked articles changes today's stock and past inventories. Entity-based
item events (with `ItemGuid`) are history only (current state is in `items` and the parent history temporal table), so
those can be deleted safely.

Recommended behavior:
1. Retention applies to all events by default **except** stock events of event-tracked articles.
2. For those, retention first **compacts**: per (article, container), write one `Creation` event dated at the cutoff
   with the net quantity, in the same transaction that deletes the older events. Net zero rows are dropped.
   Mark compaction events with `EventType` detail `OpeningBalance` (new `ItemEventType`? prefer a boolean
   `IsOpeningBalance` column) so history readers can tell.
3. Point-in-time queries before the cutoff are no longer exact. State the cutoff in the docs and let the query reject
   instants earlier than the retention horizon (HTTP 400 with the horizon in the message).
4. Retention is **off by default** (null).

If you decide not to compact, restrict the setting so it cannot target item events of event-tracked articles.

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
- Compaction keeps current inventory identical (property test: inventory before == after for random event sets).
- Permission and data-loss acknowledgement.

## Depends on

Plans 01, 08, 12 and 13 (so compaction logic sees the final event shape), 14.
