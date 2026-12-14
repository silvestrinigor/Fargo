# Real-time Updates (SignalR)

Clients such as live dashboards can receive a push when an entity changes,
instead of polling the list endpoints. The push says what happened, to which entity and who did it, and
adds its name and the details of the change when the actor may read them (see [Data](#data)). It never carries
the entity: the client reads the entity again through the REST API, which applies the actor's permissions and
partition access to that read.

Articles, items, users, user groups, service accounts and partitions produce
events.

## Architecture

```
command commits ──► outbox row (same transaction)
                      │
                      ▼
          Fargo.OutboxRelay ──► RabbitMQ topic exchange "fargo.events"
                                          │  routing key #       
                                          ▼
                              Fargo.RealtimeHub (one queue per instance)
                                          │  partition check per connection
                                          ▼
                                   SignalR clients
```

- **Only committed changes are pushed.** The outbox row is written by the
  save-changes interceptor in the same transaction as the change, so a change
  that rolls back produces no event.
- **A separate host.** `Fargo.RealtimeHub` holds the long-lived WebSocket
  connections, so the REST API (`Fargo.RestApi`) stays stateless and has no
  broker dependency. Restarting or scaling the API does not drop connections, and
  if the real-time service is down, REST keeps working. Clients are given the
  address of the service; the API does not announce it.
- **One queue per instance.** Each instance declares its own exclusive,
  auto-delete, server-named queue bound to `#` (every event). Every instance receives
  every event and sends it to its own connections, so no SignalR backplane (such
  as Redis) is needed to run several instances.

## The event message

The service consumes every integration event described in
[Integration Events](integration-events.md#the-message). What matters here:
each event carries `partitionGuids`, every partition the entity belonged to
before or after the change, so the service can decide who may see it without
reading the database. Messages of an unknown schema version are dropped.

## Who receives an event

When a client connects, the hub resolves the actor with `IActorRepository`. That
gives the same partition access, expanded down the partition tree, that the API
uses. The hub keeps that access with the connection. An event goes to a
connection only when the actor can access **at least one** of the event's
partitions. This is the same rule the API applies to reads of the entity.

An event with no partitions reaches nobody. This is deliberately stricter than
`ResolvedActor.HasAccess`, which allows entities without partitions, so a
connection never learns about something it could not read through the API.

Access is kept current in three ways:

| Trigger | Effect |
|---|---|
| Every `Realtime:AccessRefreshInterval` (default 1 minute) | The access of every connected actor is read again; a deleted or deactivated actor is disconnected. |
| Access token expires | The connection is closed (`CloseOnAuthenticationExpiration`). The client reconnects with a fresh token, which is validated again. |
| Connect | The token is validated like an API token, including the active-state and auth-version check, so a logged-out token is refused. |

## Connecting

- **Finding the service:** a client is given the address of the real-time service
  (for example `https://localhost:7571`). Nothing announces it: configure it next
  to the API address.
- **Hub:** `/hubs/fargo` on the real-time service (the `fargo-realtime`
  resource in Aspire).
- **Authentication:** a Fargo access token, from a user or a service account.
  Send it in the `Authorization: Bearer` header, or, for browsers, which cannot set
  headers on a WebSocket handshake, in the `access_token` query parameter. The
  query parameter is accepted under `/hubs` only. Query strings can end up in
  proxy and access logs, so keep them out of those logs for hub paths.
- **Client method:** `EntityChanged`, with this payload:

```json
{
  "entityType": "item",
  "guid": "a3e9d1c2-0000-4000-8000-000000000002",
  "changeType": "edited",
  "eventType": "item.moved",
  "actorGuid": "0a1b2c3d-0000-4000-8000-000000000003",
  "eventId": "6f1c2b3a-0000-7000-8000-000000000001",
  "occurredAt": "2026-11-06T14:03:22+00:00",
  "data": {
    "name": "Screw M6",
    "articleGuid": "5b1f0e7a-0000-4000-8000-000000000010",
    "fromItemContainerGuid": "8c2d4f11-0000-4000-8000-000000000011",
    "toItemContainerGuid": "9d3e5a22-0000-4000-8000-000000000012"
  }
}
```

`entityType` is `article`, `item`, `user`, `user-group`, `service-account` or
`partition`. `changeType` is:

| Value | When |
| --- | --- |
| `created` | A `.created` event. |
| `deleted` | A `.deleted` event. |
| `edited` | Any other change: an edit, an activation, a move, a permission or partition change, and so on. |
| `stock-changed` | A stock event. For `item.stock-*` the entity is the container that holds the stock and `data.articleGuid` the article: read the container's or the article's inventory again. For `article-item.*`, written for entity-tracked items, the entity is the article. |

`eventType` says what happened, in the form `<entity>.<change>` (the routing key of the integration
event, see [Integration Events](integration-events.md)): for example `item.moved`,
`user.permissions-changed`, `partition.parent-changed` or `item.stock-moved-to`. New values can appear:
treat an unknown one like its `changeType`. `actorGuid` is the user or service account that made the change
(the system actor when neither did). A capacity change of a container (`container.capacity-changed`) is sent
as an `item`.

### Data

`data` is the `data` of the [integration event](integration-events.md), so a client can show what changed
without a request. It is `null` when the event has no details or the actor may not read them. A key that is
not known must be ignored.

| Key | Meaning |
| --- | --- |
| `name` | The name of the entity, as it was when the change was saved (for an item and a container, the name of its article). It is the only way to name a deleted entity. |
| `changedFields` | The names, never the values, of the fields an edit changed. |
| `articleGuid`, `itemGuid`, `quantity`, `fromItemContainerGuid`, `toItemContainerGuid`, `producedAt` | Stock and item events, as they apply to the event. |
| `stockEffect`, `correlationGuid` | A stock event of a container: whether it increased or decreased the container's own stock, and the operation it belongs to. |
| `previousBand`, `newBand`, `usedMass`, `maxMass` | A capacity change of a container. |

The hub checks what the actor may read through the API. It sends each part of `data` only to a connection
whose actor holds the permission for it:

| Entity of the event | `name` needs | the other keys need |
| --- | --- | --- |
| `article` | `ReadArticle` | `ReadArticleEvents` |
| `article-item` | `ReadArticle` | `ReadArticleItemEvents` |
| `item`, `container` (stock events included) | `ReadArticle` | `ReadItemEvents` |
| `user` | `ReadUser` | `ReadUserEvents` |
| `user-group` | `ReadUserGroup` | `ReadUserGroupEvents` |
| `service-account` | `ReadServiceAccount` | `ReadServiceAccountEvents` |
| `partition` | `ReadPartition` | `ReadPartitionEvents` |

> **Access.** A notification reaches a connection only when its actor can access one of the entity's
> partitions. The permissions are resolved when the connection opens and read again every
> `Realtime:AccessRefreshInterval`, like the partition access, so a permission that was revoked stops
> showing details within one interval. The entity itself is never sent: read it through the REST API.
### .NET client (`Fargo.Client`)

`Fargo.Client` is the .NET client for the API and for the real-time hub. You give
it the address of each: `AddFargo` takes the API address, and
`AddFargoRealtimeClient` takes the real-time address. The real-time part wraps
the SignalR connection (`Fargo.Client.Realtime` namespace) and has its own copy
of the payload above, because it does not reference the server projects.

```csharp
// This registers the API client, its token store and refresh, and the token
// provider the real-time client uses.
services.AddFargo(new Uri("https://api.example"));

// Registers the real-time client for the address of the real-time service.
services.AddFargoRealtimeClient(new Uri("https://realtime.example"));

// Optional: refresh the stored token shortly before it expires. Without this,
// the stored token is sent as is and refreshing is up to you.
services.UseFargoRefreshingAccessTokens();

// The client uses the HTTP client's token source.
var realtime = provider.GetRequiredService<FargoRealtimeClient>();

realtime.EntityChanged += async change =>
{
    // Re-read change.Guid through the REST API.
};

realtime.Resynchronized += async () =>
{
    // Events were missed while disconnected: re-read what is on screen.
};

await realtime.StartAsync();
```


What the client does for you:

| Concern | Behaviour |
|---|---|
| Tokens | Every connect and reconnect asks the registered `IFargoRealtimeAccessTokenProvider` for a token. `AddFargo` registers one that uses the HTTP client's token source. |
| Connection loss | After a successful `StartAsync`, it reconnects without limit (0 s, then 1, 2, 4… up to `MaxReconnectDelay`), also when the server closes the connection, until `StopAsync`. It reconnects to the address it first connected to. |
| Missed events | Raises `Resynchronized` after every reconnect. |
| Duplicates | Drops an `eventId` seen in the last `DuplicateWindow` (default 1000) events. |
| Handler errors | Logged; the connection and the other handlers are unaffected. |

A failure of the first `StartAsync` is thrown to the caller, who decides
whether to retry.

To use the real-time client without the API client, register your own
`IFargoRealtimeAccessTokenProvider` before `AddFargoRealtimeClient`.
#### Tokens are your decision

The real-time client never refreshes tokens. The server closes a connection
when its token expires, so a provider used for a long-lived connection must
return a fresh one. With `Fargo.Client`, the token source decides:

- **Default (`StoredAccessTokenSource`).** Sends the stored token as is, so
  refresh it yourself (`FargoTokenRefresher.EnsureValidAsync`) before it
  expires.
- **`UseFargoRefreshingAccessTokens()`.** Refreshes shortly before expiry
  whenever a token is needed, for the HTTP requests and for the real-time connection.
- **Your own `IFargoAccessTokenSource` or `IFargoRealtimeAccessTokenProvider`.**
  For example, a service account that obtains tokens with client credentials,
  or a fixed token.

The API revokes a refresh token when it is used, so two refreshes with the same
token would log the session out. `FargoTokenRefresher` lets only one refresh run
at a time per token store, and a caller that waited reuses the result. Use one
token source, and its refresher, for the HTTP and real-time clients of a
session, which `AddFargo` does.

Browser clients use the JavaScript SignalR client directly, with the same hub
path, method name and payload.

From a terminal, `fargo realtime watch` prints the same changes live (see the
[CLI overview](../cli/overview.md#watching-live-changes)).

### What clients must handle

- **Duplicates.** Delivery is at-least-once, so the same `eventId` can arrive
  twice. Re-fetching is idempotent, so most clients can ignore this.
- **Missed events.** Events are not stored for disconnected clients. After a
  reconnect, re-read the data that is on screen.
- **Latency.** About a second from commit to push: the outbox relay polls every
  `Outbox:PollInterval` (default 1 second) when idle.

## Configuration

| Section | Key | Default | Meaning |
|---|---|---|---|
| `Realtime` | `AccessRefreshInterval` | `00:01:00` | How often the access of connected actors is read again. |
| `RabbitMqEvents` | `ExchangeName` | `fargo.events` | The topic exchange, shared with the publisher. |
| `RabbitMqConsumer` | `PrefetchCount` | `50` | Unacknowledged messages delivered ahead. |
| `RabbitMqConsumer` | `RetryDelay` / `MaxRetryDelay` | `1s` / `30s` | Backoff when the broker is unreachable or the channel closes. |

The service also needs the `Jwt` settings the API uses, so it validates the same
tokens, plus the database (`fargo-database`) and broker (`fargo-rabbitmq`)
connection strings.

## Failure behaviour

- **Broker down.** The hub keeps accepting connections. The consumer retries
  with backoff and pushes resume when the broker is back. Events wait in the
  outbox in the meantime.
- **Outbox relay down.** No events reach the broker, so nothing is pushed until
  the relay is back.
- **Malformed message, or another schema version.** It is logged, acknowledged
  and dropped. It is never requeued, so it cannot block the queue.
- **Database down.** New connections cannot be authorized, and the periodic
  refresh keeps the last known access until the database is back.

## Code map

| Piece | Location |
|---|---|
| Message contract | `Fargo.Application/IntegrationEvents/IntegrationEventMessage.cs`, `IntegrationEventTypes.cs`, `IntegrationEventJson.cs` |
| Handler abstraction | `Fargo.Application/IntegrationEvents/IIntegrationEventHandler.cs` |
| Events and partitions in the message | `Fargo.Infrastructure/Outbox/IntegrationEventDetector.cs`, `OutboxSaveChangesInterceptor.cs` |
| Broker consumer | `Fargo.Infrastructure/Messaging/RabbitMqIntegrationEventConsumer.cs` |
| Hub, routing, access refresh | `Fargo.RealtimeHub` (`Hubs/`, `Notifications/`, `Connections/`, `Services/`) |
| Hub wire contract | `Fargo.RealtimeHub/Contracts` and a copy in `Fargo.Client/Contracts/Realtime`, kept in step by `HubContractTests` and `ContractTests` |
| .NET client | `Fargo.Client` (`Realtime/`) |
| Token store, refresh, token sources | `Fargo.Client` (`Fargo.Client.Authentication`) |
| End-to-end check | `tests/Fargo.WorkflowTest/RealtimeScenario.cs` (needs the full stack and `Workflow:RealtimeServer`) |

## Not done yet

- **CORS.** Browser clients on another origin need it configured, or a reverse
  proxy that serves `/hubs/*` from the same origin as the app.
- **Pushing access changes.** Once events are published for changes to an
  actor's access, the service can refresh on those instead of on a timer.
