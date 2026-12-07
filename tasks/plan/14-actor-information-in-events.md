# 14 Record the actor in events

Original: `actor_information_in_events.txt`. Verdict: valid. Required by the entity events of plans 16 and 17.

## Current state

`Event` has `Guid`, `EventType`, `OccuredAt`. It does not record who caused the event. The actor is only in the audit
log (and that is removed with the actor).

## Plan

1. Core: add `Guid ActorGuid` to `Event` (required, no navigation). Constructors and factories take it.
   For events produced with no authenticated actor (worker, shelf-life service, container metrics) use a well-known
   system actor guid in `FargoCoreWellKnowGuids` (for example `SystemActorGuid`), not null. Do not seed an `Actor` row,
   because there is no FK.
2. EF: column `actor_guid` on `events`, index `(actor_guid, occurred_at)`, **no FK**, so deleting the actor keeps the
   event. Migration: add the column nullable, backfill existing rows with the `SystemActorGuid` value (actors for old
   events are unknown), then make it not null.
3. Application: the handlers that create events get `ICurrentActor` (they already resolve the actor) and pass
   `actor.Guid`. `SupplyOrderReceive` and item commands included.
4. DTOs and endpoints: `ItemEventDto.actorGuid`; add an `actorGuid` filter to the event queries.
5. Realtime/Outbox: plan 21 reuses the same value.
6. Docs: events are not removed with the actor; the actor guid may refer to an actor that no longer exists.
   Update `docs/concepts/audit-logs.md` (contrast: audit logs are removed with the actor) and the CLI/MCP.

## Tests

- Event created through each command stores the caller guid.
- Deleting the actor does not delete or change the event.
- Migration backfills.

## Depends on

Plan 01 (constructor change is done once). Blocks plans 16, 17, 20, 21.
