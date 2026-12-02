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

## Outcome

Done, with these differences from the plan, decided with the owner:

- **Authentication.** The first release trusts `actorGuid` in the message. The protection is at the broker: only trusted producers get publish rights on the exchange, over TLS, with their own credentials. Signed messages (a service-account token in an `authorization` header, checked against `actorGuid`) are documented in `docs/server/inbox.md` as a later option and are not implemented. HMAC with the service account secret was rejected because secrets are stored hashed.
- **Message types.** Option 3 of the discussion: `ItemEventCreated`, `ItemEventMoved`, `ItemEventDeleted`, `ItemEventLost`, `ItemEventFound` (all run `ItemEventCreateCommand`) and `ItemLost`, `ItemFound` (run `ItemSetLostCommand`). The plan had only create, move and delete, and left `ItemLost` for after plan 28.
- **No `InboxMessageProcessCommand`.** The orchestration is `InboxMessageProcessor`, a scoped service in Application. A command would wrap the per-type commands in a second transaction and audit record, and the inner commands already have their own decorators. The per-type commands run through the normal decorator pipeline, as the actor of the message (`InboxExecutionContext` is both `ICurrentActor` and `IRequestContext`, with source `Integration`).
- **Idempotency.** `inbox_messages` (primary key `MessageId`, inserted with `ON CONFLICT DO NOTHING`) recognizes a redelivery. The change and the "processed" mark cannot share a transaction, because the command commits itself. So `ItemEvent*` messages pass `messageId` as the idempotency key of the command, which is stored in the command's transaction, and `ItemLost` and `ItemFound` do nothing when repeated. A crash between the commit and the mark therefore applies nothing twice.
- **Failures.** A rejected message (invalid, unknown type or actor, permission, domain rule) is recorded `Failed` and dead-lettered through the queue's dead-letter exchange. A transient error is retried by publishing the message again with an `x-attempt` header after a doubling delay, up to `Inbox:MaxAttempts`.
- **Layout.** Host `Fargo.InboxWorker` (Aspire resource `fargo-inbox-worker`), consumer `RabbitMqInboxConsumer`, options `Inbox`, purge `InboxPurgeService` in the maintenance host (`Maintenance:Inbox`). The worker has no HTTP endpoint, so there is no health endpoint; the RabbitMQ client health check stays on. No client, CLI or MCP change, because nothing in the HTTP API changed.
- **Tests.** Real PostgreSQL with the real application pipeline (`InboxProcessingIntegrationTests`) and a real RabbitMQ container with an in-memory store (`RabbitMqInboxConsumerTests`).
