# 21 Actor guid in outbox messages

Original: `add_actor_guid_information_in_outbox_messages.txt`. Verdict: valid. Ship it with plan 20's schema bump.

## Current state

`OutboxMessage` has `Sequence, EventId, EventType, SchemaVersion, AggregateGuid, OccurredAt, Body, ProcessedAt,
Attempts, ...`. `RabbitMqEventPublisher` sets message id and the `schema-version` header. The task wants consumers to
filter by actor ("only messages from actor X").

## Plan

1. `OutboxMessage.ActorGuid` (`Guid`, indexed, no FK so it survives the actor). Backfill old rows with
   `SystemActorGuid` (plan 14).
2. Body: add `actorGuid` to the envelope (plan 20).
3. Publisher: set an AMQP header `actor-guid` and keep the routing key. Consumers filtering by header can bind a
   headers exchange later; for a topic exchange, document that the actor is in the body and header, not the key
   (putting a guid in the routing key makes bindings explode).
4. Interceptor: take the actor from `ICurrentActor` (or the system actor outside requests). It runs in infrastructure,
   so inject an `ICurrentActorAccessor` that returns null when no scope/actor exists.
5. Realtime and the client library: `Fargo.Client.Realtime` and `Fargo.Realtime.Contracts` get the new field
   (additive). Bump contract docs.
6. Docs: `docs/server/integration-events.md`, `docs/server/realtime.md`.

## Tests

- Message from an authenticated request carries the actor; one from a worker carries the system actor.
- Header is set; old messages in the table still publish.
- Contract test for the message JSON.

## Depends on

Plan 14. Done together with plan 20.

## Outcome

Done with plan 20 (schema version 3). The actor of a stored event comes from the event itself; for a deletion the
interceptor reads the authenticated caller through `IHttpContextAccessor` and falls back to the system actor.
`outbox_messages.actor_guid` is indexed and backfilled with the system actor.
