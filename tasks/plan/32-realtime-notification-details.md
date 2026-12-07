# 32 Real-time notifications carry details

Goal: a real-time notification says what happened and to what, not only that something changed, without showing a
connection more than the API would show its actor. The same details go on the RabbitMQ message.

## Current state

- `IntegrationEventMessage.Data` already holds the details of an event: the changed field names, the stock and item
  references (article, item, quantity, from and to containers) and the container capacity bands.
- `IntegrationEventNotifications.ToNotification` drops `Data`. A connection holds only its partition access, so the hub
  cannot check a permission.
- The API gates every read by permission (`ReadArticle`, `ReadItem`, `ReadArticleEvents`, `ReadArticleItemEvents`,
  `ReadItemEvents`, ...), not only by partition.
- `container.*` events are dropped as an unknown entity type.

## Design

- **One field, two tiers.** `EntityChangedNotification.Data` is the message's `Data`. The key `name` (the name of the
  entity; for an item and a container, the name of its article) needs the entity's read permission. Every other key is
  a detail of the event and needs the permission to read that entity's events.

  | Entity of the event | `name` needs | details need |
  | --- | --- | --- |
  | `article` | `ReadArticle` | `ReadArticleEvents` |
  | `article-item` | `ReadArticle` | `ReadArticleItemEvents` |
  | `item`, `container` | `ReadArticle` | `ReadItemEvents` |
  | `user` | `ReadUser` | `ReadUserEvents` |
  | `user-group` | `ReadUserGroup` | `ReadUserGroupEvents` |
  | `service-account` | `ReadServiceAccount` | `ReadServiceAccountEvents` |
  | `partition` | `ReadPartition` | `ReadPartitionEvents` |

- **The hub filters per connection.** It sends each event to up to four groups of connections (name yes or no, details
  yes or no), one `Clients(ids)` call per group. A group that may see nothing extra gets `Data` of `null`.
- **Permissions live with the partition access.** `RealtimeConnection` keeps both in one snapshot, replaced as a whole.
  The hub resolves them on connect and the refresh service reads them again every interval, so a revoked permission
  stops showing details within one `AccessRefreshInterval` (default 1 minute), like partition access.
- **Names are written at save time.** The outbox interceptor adds `name` to `Data` of every message, so RabbitMQ
  consumers get it too. The entity is in the change tracker, so the name is its new value after an edit and still known
  on a deletion, the only point where a deleted entity can be named. When the entity is not tracked (for example the
  article of an item event) the interceptor reads the name from the database.
- **No schema bump.** The change is an added key in `Data`, and the consumer drops messages of any other version, so a
  bump would drop messages during a rolling deploy. Consumers must ignore keys they do not know.
- **`container.*` events** reach clients as entity `item`, with the event type `container.capacity-changed`.

## Steps

1. Contract: `Data` on `EntityChangedNotification`.
2. Hub: permissions on `RealtimeConnection`, resolved on connect and refresh; the permission policy; grouped sending;
   the container mapping.
3. Outbox: resolve names (tracker first, then the database) and add `name` to `Data`.
4. CLI: print the details of the notification.
5. Tests for each step; update `docs/server/realtime.md`, `docs/server/integration-events.md` and `docs/cli/overview.md`.

## Not in scope

- Values of the entity other than its name (status, new partitions, ...).
- Pushing a permission change to open connections instead of waiting for the refresh.
