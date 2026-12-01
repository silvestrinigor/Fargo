# 30 Inbox pattern over RabbitMQ

Original: `implement_inbox_pattern.txt`. Verdict: valid and the largest task; do it last. Initial scope is only create,
move and delete of **event-based** items.

## Current state

- No inbox. `FEATURE-GAPS.md` mentions an orphan `ComInbox` type; it is not in the tree any more (no match in `*.cs`).
- A RabbitMQ publisher (`RabbitMqEventPublisher`) and a consumer (`RabbitMqArticleEventConsumer`, options in
  `RabbitMqConsumerOptions`) exist in `Fargo.Infrastructure/Messaging`.
- Idempotency exists for HTTP: `IIdempotentCommand`, `IdempotencyCommandHandlerDecorators`, `IdempotencyRecordRepository`
  with a purge service. The inbox can reuse the same record store keyed by message id.
- The commands the inbox calls already exist: `ItemEventCreateCommand` handles creation, movement and deletion of
  event-tracked stock. Commands pass through the decorators (permissions via actor, audit, unit of work).
- `ICurrentActor` is built from the HTTP principal. The inbox needs an implementation fed from the message.

## Design

- New worker `Fargo.InboxWorker` (a host like `Fargo.OutboxRelay`; keep Application as the owner of the logic).
  It consumes queue `fargo.inbox` bound to an exchange for commands, one message at a time per channel with manual ack.
- Message envelope (keep the task's example):
  headers `x-source-ip`, `x-correlation-id`, `x-user-agent`; body
  `{ actorGuid, messageId, messageType, occurredAt, payload }`.
  `messageType` values for the first release: `ItemEventCreated`, `ItemEventMoved`, `ItemEventDeleted`. The task's
  example uses `ItemLost`; that type belongs to plan 28 and entity-based items. Add it when plan 28 ships; say that in docs.
- **Authentication of the actor.** A guid in a body is not authentication: anyone who can publish to the queue can act
  as any actor. Choose one and document it:
  1. Broker-level trust: only trusted producers get publish rights to the exchange (vhost permissions). Simple, and
     weak if a producer is compromised.
  2. Signed messages: a service account signs `messageId + occurredAt + payload hash` (HMAC with the secret, or a
     short-lived JWT in a header `authorization`). The worker validates the signature and the actor is the token subject.
  Recommended: option 2, using the existing service-account token machinery (`ServiceTokenCommand`). The `actorGuid` field
  is then checked against the token subject, not trusted.
- **Authorization:** the worker builds an `ICurrentActor` for the actor and calls the same command handlers, which
  check permissions and partitions. Inactive actors are rejected like in HTTP.
- **Idempotency:** dedupe on `messageId` (table `inbox_messages`: `MessageId` PK, `ActorGuid`, `MessageType`, `Status`,
  `ReceivedAt`, `ProcessedAt`, `Error`). Insert first (`ON CONFLICT DO NOTHING`); if it already exists and is processed,
  ack without work. Process the command and mark processed in the same transaction as the command (unit-of-work decorator).
- **Failures:** invalid message or domain error -> record `Failed` with the error, ack, and publish to a dead-letter
  queue (`fargo.inbox.dlq`) so it is not retried forever. Transient errors (db down) -> nack with requeue and backoff.
  Poison messages that exceed N attempts go to the DLQ.
- **Audit:** `SourceType = Integration` (plan 09); `IpAddress` from `x-source-ip` if present and valid, else null;
  correlation id is recorded in the audit metadata.
- **Layering:** command types `InboxMessageProcessCommand`, handler and `IInboxMessageHandler<TPayload>` in Application
  (task requirement). Infrastructure holds the RabbitMQ consumer and the repository. The worker project only wires them.
- Operations: options `Inbox:Queue`, `PrefetchCount`, `MaxAttempts`. Health check on the connection.
  Purge processed rows after a retention window (reuse the maintenance pattern).

## Steps

1. Core/Application: message contracts, `inbox_messages` entity, process command + handler, per-type handlers calling
   existing commands, `IRequestContext` and `ICurrentActor` implementation for the inbox.
2. Infrastructure: consumer, signature validation, repository, migration, DLQ declaration.
3. Host project, AppHost (Aspire) wiring and RabbitMQ resource, `ServiceDefaults`.
4. Docs: new `docs/server/inbox.md` (message format, signing, errors), `docs/server/integration-events.md`.
5. Client library: a small `Fargo.Client` helper to publish signed messages is optional; skip unless asked.

## Tests

- Handler unit tests per message type (valid, permission denied, inactive actor, wrong container rule from plan 12).
- Duplicate `messageId` is processed once.
- Signature tampering rejected.
- RabbitMQ integration test with Testcontainers (first Testcontainers use in the repo; see GAP-18).

## Depends on

Plans 09, 12, 14, 20, 21, 28 (for `ItemLost`), and the idempotency store.
