# Operations

This page covers running and configuring the server.

## Running locally

The server is orchestrated with .NET Aspire, which needs a container runtime
(Docker or Podman). From the repository root:

```bash
dotnet run --project src/Fargo.AppHost
```

The AppHost starts persistent PostgreSQL and RabbitMQ containers, then the hosts
in dependency order:

1. **PostgreSQL** with the `fargo` database, and **RabbitMQ** with its
   management plugin.
2. **Migration service**: applies pending migrations, then exits.
3. **Initializer service**: waits for the migrations, sets up the initial system state on
   first run, then exits.
4. **HTTP API**: waits for migration and the initializer, then serves requests.
5. **Event publisher**: waits for the migrations and RabbitMQ, then publishes
   integration events. The **inbox worker** also waits for the migrations and RabbitMQ,
   then applies the commands published to the inbox queue.
6. **Real-time service**: waits for the migrations. It does not wait for
   RabbitMQ; its consumer connects when the broker is up.
7. **Maintenance service**: waits for the migrations, then deletes expired
   idempotency keys and published outbox messages, and applies the retention
   settings, on a timer. It needs only the database, so it runs without RabbitMQ.

The Aspire dashboard shows each resource, its logs and its address. The API
defaults to `https://localhost:7563` and the real-time service to
`https://localhost:7571`. See
[Architecture](architecture.md#startup-and-orchestration) for the startup graph.

## Services

| Service | Project | Responsibility |
| --- | --- | --- |
| API | `Fargo.Api` | Serves the HTTP API. |
| Real-time | `Fargo.Realtime` | Pushes changes to connected clients. See [Real-time Updates](realtime.md). |
| Event publisher | `Fargo.OutboxRelay` | Publishes integration events to RabbitMQ. See [Integration Events](integration-events.md). |
| Inbox worker | `Fargo.InboxWorker` | Applies the commands that trusted systems publish to RabbitMQ. See [Inbox](inbox.md). |
| Maintenance | `Fargo.Maintenance` | Deletes expired idempotency keys, published outbox messages and finished inbox messages, and applies event and audit log retention, on a timer. See [Idempotency](idempotency.md), [Integration Events](integration-events.md#configuration) and [Retention](#retention). |
| Migration | `Fargo.Migrator` | Applies EF Core migrations at startup, then exits. |
| Initializer | `Fargo.Initializer` | Initializes the system state at startup, then exits. |

The migration and initializer services are run-to-completion workers: they do their job
and stop, which is why the other services wait for their completion before
starting.

## Configuration

Configuration uses standard .NET sources (`appsettings.json`,
`appsettings.{Environment}.json`, environment variables).

### Connection strings

| Name | Used by | Under Aspire |
| --- | --- | --- |
| `fargo-database` | Every service | Supplied from the PostgreSQL resource. |
| `fargo-rabbitmq` | Event publisher, inbox worker, real-time service | Supplied from the RabbitMQ resource. |

### Authentication

JWT settings are bound from the `Jwt` section into `JwtOptions` and validated at
startup. The API and the real-time service must use the same settings, because
the real-time service validates the tokens the API issues. See
[Security](security.md#authentication).

### Settings by section

| Section | Service | Covered in |
| --- | --- | --- |
| `RateLimiting` | API | [Cross-Cutting Concerns](cross-cutting.md#rate-limiting) |
| `ForwardedHeaders` | API | [Behind a proxy](#behind-a-proxy) below |
| `Discovery` | API | [Discovery](#discovery) below |
| `ActorAuthorizationCache` | API, real-time | [Security](security.md#how-the-principal-is-read-and-cached) |
| `Outbox`, `RabbitMqEvents` | Event publisher | [Integration Events](integration-events.md#configuration) |
| `Inbox`, `RabbitMqConsumer` | Inbox worker | [Inbox](inbox.md#configuration) |
| `Idempotency` | API | [Idempotency](idempotency.md#configuration) |
| `Maintenance` | Maintenance | [Idempotency](idempotency.md#configuration), [Integration Events](integration-events.md#configuration), [Inbox](inbox.md#configuration), [Retention](#retention) |
| `Realtime`, `RabbitMqConsumer` | Real-time | [Real-time Updates](realtime.md#configuration) |
| `GlobalPartition`, `Administrators`, `DefaultAdmin` | Initializer | [Initial system data](#initial-system-data) below |

### Initial system data

The initializer service reads the initial system values from configuration:

| Section | Purpose |
| --- | --- |
| `GlobalPartition` | Name and description of the root partition. |
| `Administrators` | Name and description of the administrators user group. |
| `DefaultAdmin` | Nameid, password, and description of the default administrator. |

In development these default to a `Global` partition, an `administrators` group,
and an `admin` user. **Supply non-default administrator credentials outside
development.**

### Behind a proxy

When the API runs behind a reverse proxy or load balancer, enable the
`ForwardedHeaders` section so the real client IP and scheme are used for HTTPS
redirection, authentication and rate limiting:

| Setting | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `false` | Read `X-Forwarded-For` and `X-Forwarded-Proto`. |
| `KnownProxies` | empty | IP addresses of trusted proxies. |
| `KnownNetworks` | empty | Trusted networks in CIDR form, for example `10.0.0.0/8`. |

With neither list set, any peer is trusted. Only do that when the API can be
reached solely through the proxy.

### Discovery

The API serves `GET /.well-known/fargo`, so a client given only the API address
finds the real-time service. The `Discovery` section sets what it says:

| Setting | Default | Meaning |
| --- | --- | --- |
| `Discovery:Realtime:Url` | empty | Public base URL of the real-time service. When empty, the deployment has no real-time service and the document leaves it out. Must be an absolute http or https URL. |
| `Discovery:Realtime:HealthUrl` | `Url` + `/health` | Address the API probes for the status. Set it when the public address is not reachable from the API's network, or the reverse. |
| `Discovery:Api:Url` | empty | Public base URL of the API. When empty, it is built from the request, which the [forwarded headers](#behind-a-proxy) correct behind a proxy. |

The API probes the health URL at most once every 30 seconds, with a 2 second
timeout, and reports `up`, `down` or `unknown` (before the first probe). A
request never waits on the probe. Under Aspire, the AppHost sets
`Discovery__Realtime__Url` from the real-time `https` endpoint.

The document is anonymous and holds only public URLs. It is limited by the
`RateLimiting:Discovery` policy (60 per minute per client IP by default).
`GET /v1/discovery` is the authenticated companion with the server version and
the messaging names: see
[Integration Events](integration-events.md#finding-the-names) and
[Inbox](inbox.md#finding-the-names).
### Retention

How long events and audit logs are kept is a run-time setting, changed through
the API (`PUT /v1/settings/{key}`, `fargo setting set`) rather than in
configuration, so it needs no restart. Both are off by default: nothing is deleted.

| Setting key | Scope | Applies to |
| --- | --- | --- |
| `EventRetention` | none, or one event type | Every kind of event, or only that kind. A scoped value wins over the general one. |
| `AuditLogRetention` | none | Audit logs. |

Values are between 1 and 36500 days. Setting a value that would delete existing
data needs `acknowledgeDataLoss`. Reading the settings needs the "read
settings" permission and changing them "edit settings"; every change is audited.

The maintenance service applies them on its own timers. Event retention deletes
expired events, except the stock events of event-tracked articles: those are
compacted into one opening balance per container, so the stock does not change.
See [Events](../concepts/events.md#retention). Each run takes a database lock, so
when several maintenance instances run, one does the work and the others skip.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Maintenance:EventRetention:Interval` | `01:00:00` | How often event retention runs. |
| `Maintenance:EventRetention:BatchSize` | `1000` | Events deleted per statement. |
| `Maintenance:AuditLogRetention:Interval` | `01:00:00` | How often audit log retention runs. |
| `Maintenance:Inbox:Retention` | `7.00:00:00` | How long finished [inbox](inbox.md) messages are kept. |
| `Maintenance:Inbox:PurgeInterval` | `01:00:00` | How often finished inbox messages are deleted. |
| `Maintenance:AuditLogRetention:BatchSize` | `1000` | Audit logs deleted per statement. |

### Container usage figures

The mass and the volume of what is directly inside each container are stored, so
[container usage](../concepts/articles-and-items.md#container-usage) and the
maximum mass and maximum volume checks of enforced requests do not add up every item. Nested
containers are not part of a stored figure; a result is the sum over a container
and the containers inside it.

Database triggers keep a queue of containers to recalculate. They mark a
container, in the transaction of the change, when an item is added to it, removed
from it or moved in or out, when event-tracked stock is recorded in or removed
from it, and when the mass or the volume (the three dimensions) of an article
inside it changes. Triggers also see
changes the application never tracks, such as items deleted with their container
and events deleted by retention.

The maintenance service recalculates the marked containers in batches, one
transaction per batch. Several instances can run it: each batch skips containers
another instance holds, and a failed batch puts its containers back in the queue.
Every few hours it also recalculates every container, which repairs a figure
that was missed, for example after a manual change to the data.

The same transaction that stores the figures records the
[item events](../concepts/events.md#item-events). After a batch, the
service checks the capacity band of every container in it that has a maximum
mass, and of the containers that hold one whose figure changed, up to 32 levels
up. A band that changed is stored and recorded as an event by the system actor,
and the integration event goes to the outbox in the same save. So an event is
recorded about one interval after the change that caused it. The band last
reported is stored with the figure, so a container reports a band once, not at
every recalculation.

A read does not wait for the service. When a container in the result is marked,
or has no figure yet, the read calculates it on the spot, so a result reflects
every committed change. After the migration that adds the figures, every existing
container is marked, and the service calculates them.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Maintenance:ContainerMetrics:Interval` | `00:00:05` | How often marked containers are recalculated. |
| `Maintenance:ContainerMetrics:BatchSize` | `500` | Containers recalculated per transaction. |
| `Maintenance:ContainerMetrics:ReconcileInterval` | `06:00:00` | How often every container is recalculated. It does not run at startup. |

### Shelf life expiry

The maintenance service records the expiry of items, as described in
[Shelf life and expiry](../concepts/articles-and-items.md#shelf-life-and-expiry). Every
run takes the expired items that were not reported yet, oldest expiry first, in batches
of one transaction each. A batch locks its items, so several instances can run it and
no item is reported twice, and an item is marked in the transaction that records its
event, so a failed batch reports nothing. A failed run is logged and tried again at the
next interval.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Maintenance:ShelfLife:Interval` | `00:10:00` | How often expired items are looked for. An item is reported up to this long after its shelf life ended. |
| `Maintenance:ShelfLife:BatchSize` | `500` | Items reported per transaction. |

### Telemetry

Set `OTEL_EXPORTER_OTLP_ENDPOINT` to export logs, metrics, and traces via OTLP.
See [Cross-Cutting Concerns](cross-cutting.md#telemetry-opentelemetry).

## Health

The API and the real-time service map two endpoints in every environment:

| Endpoint | Meaning |
| --- | --- |
| `/health` | Ready: all checks pass, including the database check. |
| `/alive` | Live: the process is responsive. |

They return only the overall status, no component details. If a service is
exposed publicly, restrict these endpoints at the proxy or network layer.

## Environments

`ASPNETCORE_ENVIRONMENT` selects the environment. In **Development** the API
maps the OpenAPI document; outside development it enables HSTS instead.
