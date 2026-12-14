# Integration Events

Every stored event (see [Events](../concepts/events.md)) is also published as an
**integration event** to a RabbitMQ topic exchange, so other systems can react
without polling the API. Deleting an entity, which leaves no stored event, is
published too. The [real-time service](realtime.md) is one such consumer. This
page explains how events are produced, how they reach the broker, and the
contract consumers can rely on.

Articles, items, users, user groups, service accounts, partitions and containers
produce events.
## From a change to the broker

```mermaid
flowchart LR
    Save["Command saves<br/>(SaveChanges)"]
    Outbox[("outbox_messages")]
    Relay["Fargo.OutboxRelay<br/>(relay)"]
    Exchange["RabbitMQ topic exchange<br/>fargo.events"]
    Consumers["Consumers<br/>(e.g. real-time service)"]

    Save -->|same transaction| Outbox
    Outbox -->|claimed in order| Relay
    Relay -->|routing key = event type| Exchange
    Exchange --> Consumers
```

1. **The outbox.** A save-changes interceptor (`OutboxSaveChangesInterceptor`)
   adds a row to `outbox_messages` for every integration event of the save, in the
   same transaction as the change. A change that rolls back produces no event,
   and a committed change can't lose its event.
2. **The relay.** `Fargo.OutboxRelay` claims the oldest unpublished rows with
   `FOR UPDATE SKIP LOCKED`, so several relays never publish the same row. It
   publishes them in order and marks them processed. Publishing stops at the
   first failure, and that row and the ones after it are retried later, so
   order is preserved. The claim and the marks run in one transaction, owned by
   the unit of work because the publish command is transactional. When the
   relay stops, what was already published is still committed, so it isn't
   sent again.
3. **The broker.** Each event is published to the durable topic exchange
   `fargo.events`, with its event type as the routing key, as a persistent
   message. A publish only counts once RabbitMQ confirms it.

## What produces an event

| Change in the save | Event type |
| --- | --- |
| A stored event is added | ``<entity>.<type>`` in kebab case, for example ``article.created``, ``article.partitions-changed``, ``user.password-reset``, ``user-group.parent-changed``, ``service-account.secret-rotated``, ``partition.edited``, ``container.capacity-changed``, ``item.partitions-changed`` |
| A stock event of an event-tracked article is added | ``item.stock-added``, ``item.stock-removed``, ``item.stock-moved-to``, ``item.stock-moved-from``, ``item.stock-lost``, ``item.stock-found``, ``item.stock-consumed`` or ``item.stock-produced``, about the **container**. A move publishes two, one per container. Assembling or disassembling a kit writes ``stock-consumed`` and ``stock-produced`` events |
| An item event is added | ``item.created``, ``item.moved``, ``item.lost``, ``item.found``, ``item.expired``, ``item.consumed``, ``item.restored``, ``item.fixed``, ``item.unfixed`` or ``item.partitions-changed``, about the item. ``item.consumed`` is a component entering a kit item, and ``item.restored`` is it coming back when the kit is disassembled |
| The stock history of an entity-tracked item is added | ``article-item.added``, ``article-item.moved``, ``article-item.removed``, ``article-item.lost``, ``article-item.found``, ``article-item.consumed`` or ``article-item.produced``, about the article |
| An article, user, service account, user group or partition is deleted | ``<entity>.deleted`` |

The event types of each entity are the stored event types, listed in the
``*-event-types`` metadata catalogs. One stored event produces one integration
event, with the same guid, so a consumer can find it in the API history
(``/v1/article-events``, ``/v1/item-events`` and so on). The ``article-item.*``
events of entity-tracked items are the exception: the API does not list them.

- **No stored event, no integration event.** A change that records no stored event
  publishes nothing. Changes made outside the EF Core change tracker (raw SQL,
  ``ExecuteUpdate``, ``ExecuteDelete``) are not seen either.
- **Deletions** have no stored event, because the events go with the entity, so
  the save of the deletion produces ``<entity>.deleted``. Deleting an item records
  a ``Removed`` article item event, which produces ``article-item.removed`` and also
  ``item.deleted``, for the item and for each item deleted inside it.
- **Entity-tracked items publish twice.** Creating, moving, losing or finding one
  records its stock history and an item event, so it produces an
  ``article-item.*`` event about the article and an ``item.*`` event about the item,
  each with its own ``eventId``. The ``article-item.*`` data has the ``itemGuid``
  and the ``item.*`` data the ``articleGuid``, to match them.
- **A stock event names only its container.** Its data has the ``articleGuid``,
  the ``quantity``, the ``stockEffect`` (``Increase`` or ``Decrease`` of the
  container's own stock) and the ``correlationGuid`` that joins the events of one
  operation. It never names another container or an item, so a consumer that may
  see one container learns nothing about the other.
- **Opening balances** written by [event retention](operations.md#retention) are
  not published: compaction changes no stock.

## Turning events off

Every event is published unless the ``OutboxEvents:DisabledEventTypes`` setting of
the API lists it. Entries are exact event types (``item.moved``) or every event of
an entity (``article-item.*``). Stock events can be frequent for
event-tracked stock, so they are the likely candidates. A disabled event is never
written to the outbox, so enabling it again does not send the past ones.

```json
{
  "OutboxEvents": {
    "DisabledEventTypes": ["item.stock-added", "item.stock-removed", "item.stock-moved-to", "item.stock-moved-from"]
  }
}
```

## The message

Messages have schema version **4**, the same format for every entity:

```json
{
  "eventId": "6f1c2b3a-0000-7000-8000-000000000001",
  "eventType": "article.edited",
  "occurredAt": "2026-11-06T14:03:22+00:00",
  "actorGuid": "7a1c0000-0000-4000-8000-0000000000ac",
  "entityType": "article",
  "entityGuid": "a3e9d1c2-0000-4000-8000-000000000002",
  "partitionGuids": ["10000000-0000-4000-8000-000000000001"],
  "data": { "name": "Screw M6", "changedFields": ["name"] }
}
```

| Field | Meaning |
| --- | --- |
| ``eventId`` | The guid of the stored event; a new guid for a deletion. Use it to discard duplicates. |
| ``eventType`` | The routing key, see above. |
| ``occurredAt`` | When the stored event happened, in UTC (an item event can be back-dated), or when the deletion was saved. |
| ``actorGuid`` | The actor that caused the change: the actor of the stored event, or the caller for a deletion. The system actor (``00000000-0000-0000-0000-000000000005``) when no user or service account did. |
| ``entityType`` | ``article``, ``article-item``, ``item``, ``user``, ``user-group``, ``service-account``, ``partition`` or ``container``. |
| ``entityGuid`` | The entity that changed. Read its current state through the API; a deleted entity has none. |
| ``partitionGuids`` | Every partition the entity belonged to **before or after** the change. |
| ``data`` | Details, or ``null``. An edit has ``changedFields`` (names only, never values). An article item event has ``articleGuid``, ``itemGuid`` (``null`` for event-tracked stock), ``quantity``, ``fromItemContainerGuid`` and ``toItemContainerGuid``, and the addition of an item that was given a production date also has ``producedAt``. An item event has ``articleGuid``; a created, moved, lost or found one also has ``fromItemContainerGuid`` and ``toItemContainerGuid``, and a created one has ``producedAt`` when the item has a production date. An event of an operation that wrote several events has their ``correlationGuid``. A stock event has ``articleGuid`` (the stocked article), ``quantity``, ``stockEffect`` and ``correlationGuid``, and nothing about other containers or items. A container event has ``previousBand`` and ``newBand`` (the names of the capacity bands, for example ``Half`` and ``High``), and ``usedMass`` and ``maxMass``, each with a ``value`` and a ``unit`` (``kg``, ``g`` and so on). |

An article item event names the article: its ``entityType`` is ``article-item`` and
its ``entityGuid`` is the article. An item event names the item, and a stock event
the container that holds the stock, with the container's name.

The message identifies what changed, not its new state. ``partitionGuids`` lets a
consumer decide who may learn about the change without reading the database: an
actor may see the event only when it can access at least one of these
partitions. Because it includes the partitions from before the change, the
actors that just lost access are told too. The partitions are those of the
entity, except that article item events use the article's partitions, a
partition's events use the partition itself, and a container's events, its stock
events included, use the partitions of the container item (the same rule as
reading them).

The AMQP message properties carry the envelope: ``message-id`` is the event id,
``type`` is the event type, the content type is ``application/json``, the
``schema-version`` header holds the version and the ``actor-guid`` header holds the
actor. The actor is not in the routing key: a guid there would need one binding
per actor. To receive only one actor's events, filter on the header or the body
in the consumer, or bind a headers exchange. Consumers must drop messages of a
version they don't know instead of guessing.

### Version history

| Version | Change |
| --- | --- |
| 2 | Added ``partitionGuids`` to article events. |
| 3 | One format for every entity: added ``actorGuid``, ``entityType``, ``entityGuid`` (replacing ``articleGuid``) and ``data``. Article events now mirror the stored article events, so an edit of an article part that records no stored event publishes nothing, and ``article.activated``, ``article.deactivated`` and ``article.partitions-changed`` are new. |

Messages still in the outbox when the server is upgraded keep their version 2
body and header, so a version 3 consumer drops them.
## Delivery guarantees

- **At least once.** If the relay stops after the broker accepted a message but
  before marking it processed, the message is published again. Deduplicate on
  `eventId`.
- **In order** as stored, for a single relay. Consumers that use several
  channels or reorder work lose that order.
- **No events for a disconnected consumer queue.** A topic exchange drops
  messages with no bound queue. Consumers that must not miss events need a
  durable queue; the real-time service deliberately uses a temporary queue per
  instance.

## Consuming events

Bind a queue to ``fargo.events`` with the routing keys you need, for example
``article.*`` for every article event, ``*.deleted`` for every deletion, or ``#`` for
everything. The real-time service binds ``#`` with
``RabbitMqIntegrationEventConsumer`` (``Fargo.Infrastructure/Messaging``), which
hands each message to an ``IIntegrationEventHandler``. A host that wants to react
to events can reuse it by registering its own handler with
`AddFargoIntegrationEventConsumer`.

To send commands to Fargo through RabbitMQ instead, see [Inbox](inbox.md).

## Configuration

| Section | Key | Default | Meaning |
| --- | --- | --- | --- |
| `RabbitMqEvents` | `ExchangeName` | `fargo.events` | The topic exchange, used by the publisher and the consumer. |
| `RabbitMqEvents` | `PublishTimeout` | `00:00:10` | How long a publish waits for the broker's confirm. |
| `Outbox` | `PollInterval` | `00:00:01` | The relay's wait when there is nothing to publish. |
| `Outbox` | `BatchSize` | `100` | Rows claimed per batch. A full batch is followed by the next one at once. |
| `Outbox` | `MaxRetryDelay` | `00:01:00` | The longest wait after failures; the wait doubles from `PollInterval`. |
| `Maintenance:Outbox` | `Retention` | `7.00:00:00` | How long published rows are kept before `Fargo.Maintenance` purges them. |
| `Maintenance:Outbox` | `PurgeInterval` | `01:00:00` | How often `Fargo.Maintenance` runs the purge. |
| `OutboxEvents` | `DisabledEventTypes` | empty | Event types the API does not publish, see [Turning events off](#turning-events-off). |

The broker connection string is named `fargo-rabbitmq`. Under Aspire it is
supplied automatically.
