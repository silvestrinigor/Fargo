# 20 Outbox messages mirror entity events

Original: `outbox_events_should_be_similar_to_the_entity_events.txt`. Verdict: valid. It replaces the article-only
mechanism with a general one.

## Current state

- `ArticleEventDetector` inspects EF change tracker entries and emits `article.created|edited|deleted`.
  `OutboxSaveChangesInterceptor` writes `OutboxMessage` rows from them. `ArticleEventMessage` has schema version 2 with
  `PartitionGuids`.
- Relay: `Fargo.OutboxRelay` -> `RabbitMqEventPublisher` (topic exchange, routing key = event type). Consumers:
  `RabbitMqArticleEventConsumer` -> `Fargo.Realtime` hub.
- Entity events (plans 16, 17) are recorded by handlers, not by the change tracker.

## Design

- Rule from the task: every stored event produces an outbox message of the same type name; deletions (which have no
  stored event) still produce `<entity>.deleted`; item events produce messages too.
- Source of truth: the recorded event row. A SaveChanges interceptor already runs in the transaction, so it can read
  `Added` entries of type `Event` (and `Deleted` entries of owner entities) and write the outbox rows. This keeps the
  change and the message atomic and removes the need for `ArticleEventDetector` for new types. Keep the detector until
  plan 16 is live, then delete it (the article `Edited` coverage must match: parts changed without handler calls, such as
  raw EF edits, are not events any more; verify there are none).
- Routing keys: `article.created`, `item.created`, `item.moved`, `user.activated`, `partition.parent-changed`, ...
  One constant class per entity beside `ArticleEventTypes`.
- Message shape: common envelope `{ eventId, eventType, schemaVersion, occurredAt, actorGuid, entityGuid,
  partitionGuids, data }`. `partitionGuids` stays, so consumers can filter without reading the database (existing rule).
  `SchemaVersion` becomes 3 (plan 21 adds `actorGuid`; do both in one bump).
- `OutboxMessage.FromArticleEvent` becomes `FromEvent(IIntegrationEvent)`; `AggregateGuid` = entity guid.
  Event id = the stored event guid when one exists, so a consumer can join message and API history.

## Settings: what is sent

- Settings (plan 18) key `OutboxEventFilter`: per entity, per event type switches. Default: everything enabled for
  entity types that exist today (article), everything else enabled too. Use the typed `settings` table, key
  `OutboxEventEnabled` with scope = routing key, `bool`. A missing row means enabled.
- The interceptor reads the settings through a cached lookup (memory cache with short TTL, invalidated on
  `SettingSetCommand`). It must not query the database on every SaveChanges.
- Disabled events are not written to the outbox at all (not written then skipped), so toggling does not backfill.
- API/CLI: reuse `PUT /settings/OutboxEventEnabled?scope=article.edited`.

## Steps

1. Introduce envelope and `IIntegrationEvent`; migrate article messages to it (bump schema, keep old fields).
2. Interceptor reads `Event` entries and owner deletions; unit test per entity.
3. Item events: `item.created|moved|deleted` from `ItemEvent`. Note volume: event-tracked stock can be high volume;
   the setting makes it optional.
4. Add routing keys to docs `docs/server/integration-events.md`; update consumers in `Fargo.Client.Realtime` and
   `Fargo.Realtime` if they bind by key.
5. Remove the detector when parity tests pass.

## Tests

- For each stored event type there is exactly one outbox message in the same transaction; rolled back saves leave none.
- Deleted entities produce `<entity>.deleted` with the last partitions.
- Disabled setting suppresses the message.

## Depends on

Plans 14, 16, 17, 18, 21 (do 21 together with this one).

## Outcome

Done, with these differences from the plan:

- The per-event switches are configuration (`OutboxEvents:DisabledEventTypes`, exact types or `entity.*`), not a
  setting. The settings model holds durations only, and a run-time switch needs a cache invalidated across hosts; a
  setting can replace the option later without changing the message.
- `ArticleEventDetector` is gone. Article messages now mirror the stored article events, so `article.activated`,
  `article.deactivated` and `article.partitions-changed` are new, and only changes that record an event publish.
- Item events of event-tracked stock name the article as the entity (they have no item); entity-tracked item events
  name the item. Opening balances are not published.
- The real-time service binds every routing key and maps every entity, with a new `stock-changed` change type.
- Not verified: the RabbitMQ and Postgres tests (Docker unavailable).
