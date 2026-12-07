# Inbox

The inbox lets a trusted system send commands to Fargo through RabbitMQ instead of
HTTP. A worker (`Fargo.InboxWorker`) takes each message from a queue and runs the
same command handlers the API runs, so permissions, partitions, domain rules, audit
and transactions are the same. For events going the other way, see
[Integration Events](integration-events.md).

## Message types

The first release handles stock that is tracked by events, and lost and found items:

| `messageType` | Does | Payload |
| --- | --- | --- |
| `ItemEventCreated` | Adds stock to a container. | `articleGuid`, `quantity`, `itemContainerGuid` |
| `ItemEventMoved` | Moves stock between containers. | `articleGuid`, `quantity`, `fromItemContainerGuid`, `toItemContainerGuid` |
| `ItemEventDeleted` | Removes stock from a container. | `articleGuid`, `quantity`, `itemContainerGuid` |
| `ItemEventLost` | Records stock as lost from a container. | `articleGuid`, `quantity`, `itemContainerGuid` |
| `ItemEventFound` | Records lost stock as found in a container. | `articleGuid`, `quantity`, `itemContainerGuid` |
| `ItemLost` | Marks an item as lost. | `itemGuid` |
| `ItemFound` | Marks an item as found. | `itemGuid`, optional `parentItemContainerGuid` |

The `ArticleItemEvent*` messages are the same as `POST /v1/article-item-events`: they
run `ArticleItemEventCreateCommand`, and every optional field of that request exists here
too (`occurredAt`, `enforceMaxMass`, `enforceMaxVolume`). `quantity` is a plain
number of units. `ItemLost` and `ItemFound` run `ItemSetLostCommand`, as
`PUT /v1/items/{guid}/lost` does; see [Lost and found](../concepts/articles-and-items.md).
Other message types are rejected.

## The message

Publish JSON to the exchange `fargo.inbox` (a fanout exchange bound to the queue
`fargo.inbox`). Mark the message persistent.

```json
{
  "actorGuid": "1b0e0d0a-6f0c-4a5e-9a52-0f9d1f4a7c11",
  "messageId": "0b9d6c9e-5e63-4b0e-8f0a-3b8d1b8d2f10",
  "messageType": "ItemEventMoved",
  "occurredAt": "2026-03-01T10:15:00Z",
  "payload": {
    "articleGuid": "6a2d0c1c-5a77-4d2e-8c1d-9a3a5f1e0b44",
    "quantity": 12,
    "fromItemContainerGuid": "c3a4d0f2-0f5e-4e0b-b4b4-2f7a1f3c9e01",
    "toItemContainerGuid": "9e1f6b7a-2c1d-4f6a-8e55-5a0b7c4e2d22"
  }
}
```

| Field | Meaning |
| --- | --- |
| `actorGuid` | The user or service account the command runs as. |
| `messageId` | Unique per message. A repeated id is applied once. |
| `messageType` | One of the types above. |
| `occurredAt` | When the producer saw the fact. The event date is `payload.occurredAt`; when it is missing, the worker uses the time it applies the message. |
| `payload` | Depends on `messageType`. |

These optional AMQP headers describe where the message came from:

| Header | Use |
| --- | --- |
| `x-source-ip` | The address of the original caller. It is recorded in the audit log when it is a valid IP address, and ignored otherwise. |
| `x-correlation-id` | Stored with the message and visible in the logs, to follow one request across systems. |
| `x-user-agent` | Informational. |

## Who the message acts as

The worker runs the command as `actorGuid`. It rejects a message whose actor does
not exist or is inactive, and the command handlers check the actor's permissions and
partitions, exactly as for an HTTP request. The audit log records the action with
source `Integration`.

**The worker does not authenticate `actorGuid`.** A guid in a body proves nothing, so
the protection is at the broker: give publish permission on the `fargo.inbox`
exchange only to systems you trust, over TLS, each with its own credentials and with
no read or configure permission. A system that can publish can act as any actor, so
treat it like an administrator of the data it can reach, and give a producer's actor
only the permissions the producer needs when the producer is the only sender of its
messages.

A later release can sign messages: the producer sends a short-lived service-account
token in an `authorization` header, and the worker checks that `actorGuid` is the
token's subject. That removes the need to trust every publisher. It is not
implemented yet.

## Delivery and failures

RabbitMQ delivers at least once, so the worker makes a repeat harmless:

1. It records the `messageId` in the `inbox_messages` table first, with
   `INSERT ... ON CONFLICT DO NOTHING`. An id that is already `Processed` or `Failed`
   is acknowledged without running anything.
2. For `ArticleItemEvent*` messages the `messageId` is also the idempotency key of the
   command, stored in the same transaction as the change. If the worker stops after
   the change committed and before the message was marked processed, the next
   delivery returns the stored result and records no second event.
   `ItemLost` and `ItemFound` do nothing when the item is already in that state.
3. The message is acknowledged after its result is recorded.

| Result | What the worker does |
| --- | --- |
| Applied, or already applied | Acknowledges. The row is `Processed`. |
| Rejected: invalid body, unknown type, bad payload, unknown or inactive actor, missing permission, domain rule | Records the row as `Failed` with the error and sends the message to the dead-letter queue `fargo.inbox.dlq`. It is not retried, because resending it unchanged cannot succeed. A body that is not a valid envelope has no row. |
| Transient error, such as the database being down | Waits, then publishes the message again to the queue with an incremented `x-attempt` header. After `Inbox:MaxAttempts` tries it records the row as `Failed` and dead-letters it. |

Messages are applied one at a time, in the order the queue delivers them. Read
`fargo.inbox.dlq` in the RabbitMQ management UI, fix the cause, and publish the
message again with a new `messageId` if it should still apply.

## Finding the names

An authenticated client reads the names in the inbox from
`GET /v1/discovery` (`fargo server info --messaging`), so they need not be copied
by hand. The API binds `Inbox` only to report them: give it the same values as
the worker. The document holds no broker address and no credentials.
## Configuration

| Setting | Default | Meaning |
| --- | --- | --- |
| `Inbox:Queue` | `fargo.inbox` | The queue the worker consumes. The dead-letter queue is `<queue>.dlq`. |
| `Inbox:Exchange` | `fargo.inbox` | The fanout exchange producers publish to. |
| `Inbox:PrefetchCount` | `10` | Messages the broker sends ahead. They are still applied one at a time. |
| `Inbox:MaxAttempts` | `5` | Tries for a message that fails for a transient reason. |
| `Inbox:RetryDelay` | `00:00:02` | Wait before the second try. It doubles for each try. |
| `Inbox:MaxRetryDelay` | `00:01:00` | The longest wait between tries. |
| `Maintenance:Inbox:Retention` | `7.00:00:00` | How long a `Processed` or `Failed` row is kept, counted from when the message was received. The maintenance service deletes older rows. |
| `Maintenance:Inbox:PurgeInterval` | `01:00:00` | How often the purge runs. |

A message id is recognized as a duplicate only while its row exists, so keep the
retention longer than the longest time a producer can redeliver a message.

The worker needs the `fargo-database` connection string and the `fargo-rabbitmq`
connection. Under Aspire it starts after the migrations and RabbitMQ. If the broker is
down, the worker keeps trying to connect with a growing delay. The reconnect delay is
set by `RabbitMqConsumer:RetryDelay` and `RabbitMqConsumer:MaxRetryDelay`.