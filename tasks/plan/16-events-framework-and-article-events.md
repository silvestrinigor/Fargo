# 16 Entity event framework, starting with article events

Original: `article_events.txt`. Verdict: valid. This plan defines the pattern that plan 17 repeats for four entities,
so design it once.

## Current state

- `Event` is a TPT base (`events` table) with one derived type, `ItemEvent` (`item_events`), `EventType` enum `{ Item }`.
- Article changes already produce outbox messages (`ArticleEventDetector`), but there is no stored article event
  history and no query.
- Entity events are append-only (plan 05), owned by the entity (plan 10), carry the actor (plan 14).
- Existing access pattern for item events: permission (`ReadItemEvents`) plus partition access of the article.

## Design

- One derived event table per entity: `article_events`, with `ArticleGuid` as a **cascade FK** to `articles`
  (events die with the article, task requirement). `EventType` gets `Article = 1`.
- `ArticleEventType` enum (`article_event_types` lookup): `Created=1, Edited=2, Activated=3, Deactivated=4,
  PartitionsChanged=5`. Optional jsonb `Details` listing changed fields (names only, no values that could be secret).
- Recording point: do **not** use a SaveChanges interceptor for events. The audit log already records commands; events
  are domain facts. Record them in the command handlers through a small helper
  `IEntityEventRecorder` (Application) so the intent is explicit and testable. The outbox interceptor can later read
  from the recorded events (plan 20).
- Query: `GET /article-events` with `Page`, `Limit`, `Sort` (default `-occurredAt`), filters `articleGuid`,
  `eventType`, `actorGuid`, `periodStart`, `periodEnd`. Follow `ItemEventsQuery` exactly.
- Access: permission `ReadArticleEvents` (new action) and partition access to the article, applied with the same
  partition filter used by article reads (`PartitionFilterExtensions`). No access to the article means no events.
- Deletion: no `Deleted` event, since the event would be deleted with the article. The outbox message still goes out.

## Steps

1. Core: `ArticleEvent : Event`, factories per type. Takes `articleGuid`, actor guid, `occurredAt` (plans 01 and 14).
2. Application: record in `ArticleCreate`, `ArticleUpdate`, `ArticleSetPartitions`, `ArticleSetActive` handlers.
   One event per command, `Edited` carries the field list. Query `ArticleEventsQuery` and handler, DTO.
3. Infrastructure: configuration, repository (`IArticleEventQueryRepository`), migration, lookup table.
4. API: `ArticleEventEndpointRouteBuilderExtension` mapped in the API host; rate limit like item events.
5. Permission value, migration to grant to administrators, catalog entry `ArticleEventTypes`.
6. Clients: Kiota, CLI `fargo article events`, MCP `fargo_article_events_list`. Docs: new concept page
   `docs/concepts/events.md` describing the shared rules (append-only, entity-owned, actor guid, retention).
7. Realtime: no change here; plan 20 reuses the same events for realtime.

## Tests

- One test class per command asserting the recorded event type and actor.
- Access tests: no permission, no partition access, deleted article cascade.
- Sort default and filters.

## Depends on

Plans 01, 04, 05, 08, 10, 14, 15. Blocks plan 17.
