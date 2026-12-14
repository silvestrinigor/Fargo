# Persistence

Persistence lives in `Fargo.Infrastructure`. It implements the repository
interfaces defined by the application layer using **Entity Framework Core 10**
over **PostgreSQL** (via **Npgsql**).

## DbContext and conventions

`FargoDbContext` is the EF Core context. It is registered by
`AddFargoInfrastructure` and configured to:

- Use Npgsql with the `fargo-database` connection string.
- Apply the **snake_case naming convention** (`UseSnakeCaseNamingConvention`),
  so `ParentPartitionGuid` becomes the column `parent_partition_guid` and
  `AuditLog` becomes the table `audit_logs`.
- Record applied migrations in the `__ef_migrations_history` table.

Entity-to-table mapping is defined by `IEntityTypeConfiguration<T>` classes under
`Fargo.Infrastructure/Persistence/Configurations` (one per entity), keeping
mapping out of the domain types.

### Save-changes interceptors

Two interceptors run on every `SaveChanges`, whichever code path calls it, and
add their rows in the same transaction as the change:

| Interceptor | Writes | Purpose |
| --- | --- | --- |
| `OutboxSaveChangesInterceptor` | `outbox_messages` | An integration event for each changed article. See [Integration Events](integration-events.md). |
| `AuthorizationStampSaveChangesInterceptor` | `authorization_stamps` | A new authorization stamp when permissions or partition access change, which invalidates the authorization cache. See [Security](security.md#how-the-principal-is-read-and-cached). |

Changes made outside the change tracker (raw SQL, `ExecuteUpdate`,
`ExecuteDelete`) bypass both.

### Item events and stock events

Two table-per-type tables derive from the `events` base table, which holds
`occurred_at`, `actor_guid` and the event type:

- **`item_events`** is the history of items. Each row has `item_guid`, a foreign
  key to the item with **cascade delete**, so deleting an item deletes its events.
  A move holds the origin and destination containers (`from_item_container_guid`
  / `to_item_container_guid`), plain values and not foreign keys, so an event
  keeps naming a container after it is deleted; either is `NULL` when the item
  was loose or the type records no movement. A capacity-changed event holds the
  previous and new band and the used and maximum mass. A `correlation_guid` joins
  an item's own event to the stock events of its containers. Indexed by
  `item_guid` and `correlation_guid`.
- **`stock_events`** is the stock of event-tracked articles, each row a change to
  the **own stock** of one container. It has `container_guid`, a foreign key to
  the container item with **cascade delete**, so deleting a container deletes its
  stock history; `article_guid`, a foreign key to the article with cascade, so
  deleting an article deletes its stock events in every container;
  `stock_event_type`; `quantity` (a `Scalar` persisted as `double precision`,
  always strictly positive); `stock_effect` (Increase or Decrease of the
  container's own stock); and a nullable, non-unique `correlation_guid` that joins
  the two halves of a move and the events of a kit assembly. Indexed by
  `container_guid`, by `(article_guid, container_guid)` for the stock sum, and by
  `correlation_guid`.

Because each is the derived table of a table-per-type mapping, a cascade from the
owner reaches only the derived row, so a trigger deletes the matching `events`
row: `tr_item_events_delete_base_row` and `tr_stock_events_delete_base_row`. The
base `events.actor_guid` is not a foreign key, so an event stays when its actor is
deleted; rows that predate actor tracking have the system actor
`00000000-0000-0000-0000-000000000005`.

- Event-tracked articles have no per-unit item, so clients record their stock
  through `/stock-events` and it lives only in `stock_events`.
- Entity-tracked items record a stock event of their container too, a quantity of
  1, written by the application in the same transaction when the item is created,
  moved, lost, found or deleted. These share the `correlation_guid` of the item's
  own `item_events` row, and are history only: the stock of an entity-tracked
  article is its items. Deleting a container deletes the items inside it through a
  cascading foreign key, so the delete command first records the stock removal for
  each contained item.
### Reference tables

Every enum stored in a column has a **reference table** with `id` and `name`,
and the column is a foreign key to it. The database can then tell what a number
means and rejects numbers that are not members of the enum.

| Table | Enum | Referenced by |
| --- | --- | --- |
| `entity_types` | `EntityType` | `entities.entity_type` |
| `event_types` | `EventType` | `events.event_type` |

| `item_event_types` | `ItemEventType` | `item_events.item_event_type` |
| `stock_event_types` | `StockEventType` | `stock_events.stock_event_type` |
| `stock_effects` | `StockEffect` | `stock_events.stock_effect` |
| `item_status_types` | `ItemStatus` | `items.status` |
| `actor_types` | `ActorType` | `actors.actor_type` |
| `article_types` | `ArticleType` | `articles.article_type` |
| `article_tracking_modes` | `ArticleTrackingMode` | `articles.tracking_mode` |
| `supply_order_statuses` | `SupplyOrderStatus` | `supply_orders.status` |
| `audit_log_types` | `AuditLogType` | `audit_logs.audit_log_type` |
| `audit_source_types` | `AuditSourceType` | `audit_logs.source_type` |
| `action_types` | `ActionType` | `actor_permissions`, `user_group_permissions` |

The enum is the only source of truth. The code uses it directly and never reads
these tables. Their rows are generated from the enum by `EnumLookupConfiguration`
(EF Core `HasData`), so adding a member and then adding a migration inserts the
new row. Members are append-only: renumbering or removing one fails while rows
still use it. `EnumLookupTests` checks that each table matches its enum.

Permissions are rows, not arrays: `actor_permissions` (permissions granted
directly to an actor) and `user_group_permissions`, each keyed by the owner and
the `action_type`. Deleting the actor or group deletes its permissions.

## Repositories

Each resource has two repository interfaces in the application layer:

- a **write** repository (`IXRepository`) for loading and persisting aggregates,
- a **query** repository (`IXQueryRepository`) for read-only projections to DTOs.

Both are implemented by a single class per resource (for example
`ArticleRepository`) and registered as scoped services in
`AddFargoRepositories`. Writes are committed through `IUnitOfWork`
(`UnitOfWork`), which wraps `SaveChanges` so a handler commits all of its changes
in one transaction. Commands that must read and write consistently run inside an
explicit transaction instead (see [Architecture](architecture.md#cqrs)).

Read queries apply the actor's partition access as a filter and project directly
to DTOs, so reads never over-fetch or leak entities the actor cannot see.

Inventory for event-tracked articles is computed with raw recursive SQL over
`stock_events` (every stock event of the article) as the **net of signed
quantities** — the quantities that increased a container's stock minus those that
decreased it — optionally bounded by an `occurred_at <= at` instant and expanded
over the live container subtree. Each row is signed by its `stock_effect`, so an
Increase adds stock and a Decrease removes it. Only containers that still exist
count: the stock inside a deleted container is out of the system. The article and
container inventory query handlers branch on the article's tracking mode and merge
entity-based counts with event-based net quantities per article.

## Audit logs

Audit logs are stored in the `audit_logs` table. The metadata bag is serialized
to a PostgreSQL **`jsonb`** column through a value converter, so arbitrary typed
metadata (strings, numbers, booleans, nested objects and arrays) is stored
without a fixed schema. The audit log type is one value per command, so the command
name is not stored. The remote address is a PostgreSQL `inet` column. Indexes support the common access patterns — by actor
and time, and by time alone. The `actor_guid` column is a foreign key to the
actors table with cascade delete, so deleting an actor deletes its audit logs.

## Migrations

Migrations are EF Core migrations under `Fargo.Infrastructure/Migrations`. A
design-time factory (`FargoDesignTimeDbContextFactory`) lets the EF tools build
the context without running the host.

### Adding a migration

From the repository root, after changing the model or an entity configuration:

```bash
dotnet ef migrations add <MigrationName> \
  --project src/Fargo.Infrastructure \
  --startup-project src/Fargo.Infrastructure
```

Column and table names follow the snake_case convention automatically. Review
the generated migration before committing it. EF Core cannot move data between
shapes, so when a change replaces a column (as `AddEnumLookupsAndNormalizePermissions`
did with the jsonb permissions), edit the migration to copy the data in `Up` and
`Down`, mark the edit with a comment, and test both directions.

### Applying migrations

Migrations are applied automatically at startup by the **migration service**
(`Fargo.Migrator`), which calls `Database.MigrateAsync()` through an EF
execution strategy (so transient failures are retried). In the Aspire
orchestration the migration service runs before the API, and the API waits for
it to complete. See [Operations](operations.md).

## System initialization

After migrations, the **initializer service** (`Fargo.Initializer`) initializes the
system on first run by executing `InitializeSystemCommand`, which creates:

1. the **global partition** (the root of the partition hierarchy),
2. the **administrators** user group, and
3. the **default administrator** user.

The names, description, and default admin credentials come from configuration
(`GlobalPartition`, `Administrators`, and `DefaultAdmin` sections). See
[Operations](operations.md#configuration).
