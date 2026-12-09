# SQL helpers

Read-only queries for looking at a Fargo database from `psql`. They never change data.

## Running one

```bash
psql "$FARGO_DB" -f scripts/sql/audit-logs/recent.sql
psql "$FARGO_DB" -v actor=admin -v days=7 -f scripts/sql/audit-logs/by-actor.sql
```

`FARGO_DB` is the connection string of the database, for example the `fargo-database` connection string that the
Aspire dashboard shows for the `fargo-postgres` resource.

## Running one inside psql

Open `psql`, type the variables one per line, then paste the whole file or run it with `\i`:

```text
\set actor admin
\set days 7
\i scripts/sql/audit-logs/by-actor.sql
```

Inside the Docker container (see below), the path is where you copied the scripts, for example
`\i /sql/audit-logs/by-actor.sql`.

- **Pasting:** the scripts work when pasted as a block. Terminals send a paste as one block ("bracketed paste"),
  and psql then reads the block as one line, so every backslash command in the scripts ends with `\\`, the psql
  separator that ends a backslash command before the next line.
- **Your own `\set` lines:** type each one and press Enter, or end it with `\\` if you paste it together with other
  lines. Otherwise `\set` takes the next line as part of its value.
- **Required variables:** if one is missing, the script prints which one to set, and psql adds
  `query ignored; use \endif or Ctrl-C to exit current \if block`. Nothing runs, and your session keeps going.
- **Defaults:** a script never changes the variables you set. It keeps its own defaults in private copies (`_days`,
  `_limit`), so running one script does not change the defaults of the next.
- **Your values stay:** `\set days 7` applies to every script you run after it, until you remove it with
  `\unset days`. `\set` with no arguments lists everything that is set.
- **Quotes:** put a value with spaces in single quotes (`\set article 'Rice bag'`). Without them, `\set` joins the
  words with no space between them.
To be sure a script cannot write, even if someone edits it, open the session read-only:

```bash
PGOPTIONS="-c default_transaction_read_only=on" psql "$FARGO_DB" -f scripts/sql/audit-logs/recent.sql
```

## Conventions

- **Variables:** a script reads its inputs from `psql` variables (`-v name=value`). The comment at the top of the
  file lists them. A variable without a default is required, and the script says so and stops when it is missing.
- **Bounded:** a script that reads many rows takes `days` and `limit`, with defaults.
- **Names, not numbers:** types, sources and actor types are joined from their reference tables.
- **Tested:** `SqlHelperTests` in `Fargo.Infrastructure.Tests` runs every file against a migrated database, so a
  migration that renames a column fails the test and names the file to fix.

## Audit logs (`audit-logs/`)

| File | Shows |
|---|---|
| `recent.sql` | The latest entries. |
| `by-actor.sql` | What one actor did. |
| `by-type.sql` | Entries of one command type. |
| `by-ip.sql` | Entries from an address or a network. |
| `llm-requests.sql` | Entries the caller declared were made by an LLM agent. |
| `metadata-search.sql` | Entries whose metadata has a key, optionally with a value. |
| `activity-per-day.sql` | Entries per actor and day. |
| `size-and-retention.sql` | Row count, date range and size. |
| `reference.sql` | Type and source names with their numbers. |

The `metadata` column has no index. Filter by time first, and keep the window short for `metadata-search.sql`.

## Events (`events/`)

An event is a record of a change to an entity. `events` holds the common part (when, who, which kind) and one
table per kind holds the rest.

| File | Shows |
|---|---|
| `recent.sql` | The latest events of every kind. |
| `by-actor.sql` | The events one actor caused. |
| `by-kind.sql` | The events of one kind. |
| `counts-per-day.sql` | Events per day and kind. |
| `history.sql` | Everything recorded about one entity, from any GUID. |
| `item-events.sql` | Item events: created, moved, lost, found, expired, capacity. |
| `article-events.sql` | Article events and the fields they changed. |
| `article-item-events.sql` | Stock movements with quantities. |
| `assemblies.sql` | Assemblies and disassemblies of kits and packs, with the number of stock events each wrote. |
| `user-events.sql` | User events. |
| `user-group-events.sql` | User group events. |
| `service-account-events.sql` | Service account events. |
| `partition-events.sql` | Partition events. |
| `compactions.sql` | Runs that compacted old stock events. |

## Items (`items/`)

| File | Shows |
|---|---|
| `lost.sql` | Items marked lost, and when. |
| `by-article.sql` | The items of an article and where they are. |
| `container-contents.sql` | What is directly inside a container. |
| `kit-genealogy.sql` | The consumed component items a kit item was built from, at any depth. |
| `container-tree.sql` | A container and everything nested inside it. |
| `expiring.sql` | Items that expired or expire soon. |
| `location-history.sql` | The containers an item has been in. |
| `container-metrics.sql` | The mass, volume and capacity band of each container. |
| `container-metrics-backlog.sql` | Containers waiting for their metrics to be recalculated. |

## Articles (`articles/`)

| File | Shows |
|---|---|
| `list.sql` | Articles with type, tracking mode and item count. |
| `composition.sql` | What an article is made from and what is made from it. |
| `items-per-article.sql` | Items per article, by status. |
| `containers.sql` | Container articles with their limits. |

## Access (`access/`)

| File | Shows |
|---|---|
| `actors.sql` | Users and service accounts. |
| `user-permissions.sql` | The permissions of an actor and where each comes from. |
| `actor-partitions.sql` | The partitions an actor belongs to or can access. |
| `user-groups.sql` | The user group tree with member counts. |
| `group-members.sql` | The members of a group. |
| `partitions-tree.sql` | The partition tree with what sits in each. |

## Auth (`auth/`)

| File | Shows |
|---|---|
| `login-attempts.sql` | Login attempts, successful and failed. |
| `failed-logins.sql` | Repeated failures by identifier and address. |
| `refresh-tokens.sql` | Active, expired and revoked refresh tokens per user. |
| `password-expiry.sql` | Users who must change their password. |

## Messaging (`messaging/`)

| File | Shows |
|---|---|
| `outbox-backlog.sql` | Integration events waiting to be published. |
| `outbox-failures.sql` | Events that failed to publish, with the error. |
| `inbox-status.sql` | Inbox messages by status. |
| `inbox-failures.sql` | Inbox messages that failed, with the error. |
| `idempotency-keys.sql` | Stored idempotency keys by command. |

## Supply orders (`supply-orders/`) and settings (`settings/`)

| File | Shows |
|---|---|
| `supply-orders/open.sql` | Supply orders that are not finished, with quantities received. |
| `supply-orders/lines.sql` | The lines of one order. |
| `settings/settings.sql` | The stored settings, such as retention. |

## Database (`database/`)

These read the Postgres catalog, so they work for every table, and a new table or column needs no change to them.
Most take an optional `schema` (default `public`).

| File | Shows |
|---|---|
| `tables.sql` | Every table with an estimated row count and its size. |
| `row-counts.sql` | The exact row count of every table (reads every table). |
| `columns.sql` | The columns of one table. |
| `foreign-keys.sql` | Foreign keys, and what a delete cascades to, for all tables or one. |
| `indexes.sql` | Indexes with size and use, for all tables or one. |
| `unused-indexes.sql` | Indexes never used since the statistics were reset. |
| `missing-fk-indexes.sql` | Foreign keys with no index on their columns. |
| `vacuum.sql` | Dead rows and the last vacuum and analyze per table. |
| `activity.sql` | Sessions that are running something. |
| `locks.sql` | Sessions waiting for another session, and who blocks them. |
| `migrations.sql` | The applied EF Core migrations. |
| `lookups.sql` | The values of every enum reference table. |
| `find-guid.sql` | Every table and column that holds a given GUID. |