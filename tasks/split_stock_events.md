# Split stock events from item events

Move the stock events out of `item_events` into their own event table, `stock_events`, with their own
endpoints under `/stock-events` and their own integration events, `stock.*`. Item events go back to being the
history of items only.

Read `tasks/container_owned_stock_events.md` first: it explains why stock events belong to the container, how a
move is two events joined by a correlation, and how entity items record history-only stock events. This change
keeps all of that and only changes where the events are stored and served.

## Why

Stock events and item events share `item_events` today. A stock event is a row whose `stock_effect` is set, and
the schema cannot enforce that it has an article, a quantity and an effect: only the factories do. Every stock
query filters on `stock_effect IS NOT NULL`, and `GET /item-events` mixes both kinds.

## Decisions

| Question | Decision |
| --- | --- |
| Table and type | `stock_events`, entity `StockEvent`, TPT-derived from `events` like the other event tables. |
| Event type | New `EventType.Stock = 7`, so it is its own retention scope. `EventType.Container` (6) is item history only. |
| API | Reads and writes move to `/stock-events`: `GET /stock-events`, `POST /stock-events/added`, `removed`, `moved`, `lost`, `found`, `assembled`, `disassembled`. `/item-events` keeps only `GET`, item history only. |
| Entity items | Their history-only container stock events move to `stock_events` too. One table holds all stock. |
| `article_guid` | Keep the foreign key to `articles`, with cascade, as today. |
| Type names | Keep `StockAdded`, `StockRemoved`, `StockMovedTo`, `StockMovedFrom`, `StockLost`, `StockFound`, `StockConsumed`, `StockProduced`, `StockOpeningBalance`, now in their own `StockEventType` enum. |
| Integration events | Publish `stock.<type>` (for example `stock.stock-added`, see the open check below), entity type `stock`, entity guid = the container, partitions of the container. Realtime: `stock-changed` about the container. |
| Compatibility | None. The system is in development: refactor and delete. |

## Model

`StockEvent : Event`, table `stock_events`, `EventType.Stock`.

| Column | Type | Meaning |
| --- | --- | --- |
| `guid` | uuid, PK, FK to `events` cascade | The event. |
| `container_guid` | uuid, FK to `items` cascade, required | The container whose own stock changed. Deleting the container deletes its stock events. |
| `article_guid` | uuid, FK to `articles` cascade, required | The stocked article. |
| `stock_event_type` | smallint, FK to `stock_event_types`, required | The type. |
| `quantity` | double, required | Strictly positive. 1 for an entity item. |
| `stock_effect` | smallint, FK to `stock_effects`, required | Increase or Decrease of the container's own stock. |
| `correlation_guid` | uuid, nullable, not unique | Joins the events of one operation. |

Indexes: `(article_guid, container_guid)`, `container_guid`, `correlation_guid`.

`StockEventType` values start at 1 (append-only, own reference table `stock_event_types`):
StockAdded 1, StockRemoved 2, StockMovedTo 3, StockMovedFrom 4, StockLost 5, StockFound 6, StockConsumed 7,
StockProduced 8, StockOpeningBalance 9.

`ItemEvent` loses `ArticleGuid`, `Quantity`, `StockEffect` and the stock factories. It keeps `CorrelationGuid`, so an
item's own event still joins the stock events of its containers. `ItemEventType` values 12 to 20 are removed from
the enum and from `item_event_types`.

The stock factories move from `ItemEvent` to `StockEvent` with the same signatures and rules:
`NewStockAddedEvent`, `NewStockRemovedEvent`, `NewStockLostEvent`, `NewStockFoundEvent`, `NewStockConsumedEvent`,
`NewStockProducedEvent`, `NewStockMovedEvents`, `NewStockOpeningBalanceEvent`, and the entity item ones
(`NewItemStockAddedEvent` ... `NewItemStockRelocatedEvents`).

## Phases

1. **Core.** `StockEvent`, `StockEventType`, `IStockEventRepository`, `EventType.Stock`. Move the factories and
   `ItemStockEventTests` to `StockEvent`. Remove the stock fields and types from `ItemEvent`. `ArticleStockCompaction`
   stays as it is.
2. **Persistence.** `StockEventConfiguration`, lookup `stock_event_types`, `DbSet<StockEvent> StockEvents`,
   `StockEventRepository`. Migration:
   - create `stock_events` and `stock_event_types`;
   - move every `item_events` row with `stock_effect IS NOT NULL` to `stock_events` (same guid; map
     `item_event_type` 12..20 to 1..9; set `events.event_type` to 7);
   - drop `article_guid`, `quantity`, `stock_effect` and their indexes and foreign keys from `item_events`, and the
     rows 12..20 of `item_event_types`;
   - move the metrics trigger `tr_item_events_mark_stock_containers` to `stock_events` (mark `container_guid` on
     insert and delete), add the base-row delete trigger on `stock_events`
     (`EventBaseRowTriggerMigrationExtensions.CreateEventBaseRowTrigger("stock_events")`), and point the article mass
     and volume functions (`fn_item_container_metrics_mark_articles`, `fn_item_container_metrics_mark_volume`) at
     `stock_events`;
   - move retention settings scoped to `Container` that were meant for stock: copy each `Container`-scoped
     `EventRetention` setting to a `Stock`-scoped one, so retention behaves the same after the split.
3. **Stock SQL.** Rewrite on `stock_events` (drop the `stock_effect IS NOT NULL` filters, `item_guid` becomes
   `container_guid`): `ArticleRepository.GetEventInventoryInfoByGuidAsync` (two queries),
   `ItemRepository.GetEventNetQuantityAsync` and `GetEventInventoryInfoByGuidAsync`, `ContainerMetricsCalculator`
   (`event_net`, `event_lost_net`), `ItemStockHistoryRepository` (`GetArticlesToCompactAsync`,
   `DeleteStockEventsBeforeAsync`), `RetentionRepository` (the `Container` branch becomes a plain delete; a `Stock`
   branch deletes only stock events of entity-tracked articles, which are history only), and
   `PurgeExpiredEventsCommand` (the stock cutoff comes from the `Stock` retention).
4. **Write path.** The stock commands in `Commands/Stock` and the entity item handlers (`ItemCreate`, `ItemDelete`,
   `ItemSetLocation`, `ItemRemoveFromContainer`, `ItemSetLost`, `ItemAssemble`, `ItemDisassemble`,
   `SupplyOrderReceive`) write stock events through `IStockEventRepository`. `CompactArticleStockCommand` writes the
   opening balances there.
5. **Read path and API.** `StockEventDto`, `StockEventsQuery` (filters: container, article, correlation, event type,
   actor, period; sort occurredat, stockeventtype, containerguid; a decrease before an increase at the same instant;
   access through the container's partitions; permission `ReadItemEvents`, or add `ReadStockEvents` if you prefer a
   separate one: decide in this phase), `StockEventEndpoints` with the `GET` and the seven `POST`s moved from
   `ItemEventEndpoints`. `ItemEventDto` and `ItemEventsQuery` lose the stock fields and the `articleGuid` filter, and
   keep `correlationGuid`. `MetadataEndpoints` gets `/metadata/stock-event-types`.
6. **Outbox and realtime.** `IntegrationEntityTypes.Stock = "stock"`; `IntegrationEventDetector` publishes a
   `StockEvent` as `stock.<type>` about the container (`PartitionOwnerKind.Item`, owner = container), data
   `articleGuid`, `quantity`, `stockEffect`, `correlationGuid`, opening balances skipped. Remove the stock branch of
   `ItemData` and `IntegrationEventTypes.ItemStockPrefix`. Realtime maps entity type `stock` to `stock-changed` about
   the item (container), and `NotificationDataPolicy` gives it `ReadArticle` for the name and the read permission
   chosen in phase 5 for the details.
7. **Surfaces.** Regenerate the Kiota client. CLI: `fargo stock add|remove|move|lost|found|assemble|disassemble|list`
   (a new top-level group; remove `fargo item event`, and the stock filters and columns from
   `fargo item item-events`); add the `stock` group to `CLI_GROUPS` in `scripts/generate-cli-docs.sh`. CLI enum
   mirrors: `EventType.Stock`, `StockEventType`, trimmed `ItemEventType`. MCP: `fargo_stock_events_*` tools and
   `fargo_stock_events_list`; trim `fargo_item_events_list`. Inbox handlers keep their message types. Simulation
   worker and WorkflowTest use `V1.StockEvents`. SQL helpers in `scripts/sql/events` read `stock_events`.
8. **Docs.** `concepts/events.md` (stock events get their own path and table, retention scope `stock`),
   `concepts/articles-and-items.md` (paths), `server/integration-events.md` (`stock.*`), `server/realtime.md`,
   `server/inbox.md`, `server/persistence.md` (lookup tables), `server/domain-model.md`, `web-api/overview.md`,
   `web-api/idempotency.md`, `server/idempotency.md`, `mcp/overview.md`, `server/operations.md` (retention scopes).
   Regenerate the CLI reference and the swagger document.
9. **Tests.** Move the stock tests to `StockEvent`: `ItemStockEventTests`, `StockCommandHandlerTests`,
   the entity handler tests (stock events through `IStockEventRepository`), `StockEventPersistenceTests`,
   `EventInventoryTests`, `ContainerMetricsPersistenceTests`, `ContainerVolumePersistenceTests`,
   `LostFiguresPersistenceTests`, `LostItemsPersistenceTests`, `RetentionPersistenceTests`, the outbox and realtime
   tests, `EnumLookupTests`, `tests/Fargo.Infrastructure.Tests/Common/StockEvents.cs`, the CLI and MCP tests.
   Add a migration test that a stock row in `item_events` ends up in `stock_events` with the same guid and the
   mapped type.

## How to verify

- `dotnet test Fargo.slnx` passes (Infrastructure needs Docker for Testcontainers; 8 tests are skipped on purpose).
- `docfx metadata docs/docfx.json` then `docfx build docs/docfx.json` builds with 0 warnings. The full
  `docfx docs/docfx.json` also builds a PDF, which needs a headless Chrome download.
- Regenerate the generated docs with Git Bash and `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`, so the CLI help is in
  English.

## Open checks

- **Event type names in routing keys.** With `StockEventType.StockAdded`, `IntegrationEventTypes.For("stock", ...)`
  gives `stock.stock-added`. Decide in phase 6 whether to strip the `Stock` prefix in the routing key
  (`stock.added`, `stock.moved-to`) while keeping the enum names.
- **Read permission.** Reuse `ReadItemEvents` or add `ReadStockEvents` (phase 5).
- **Retention move.** Confirm that copying `Container`-scoped retention to `Stock` is what you want, rather than
  starting `Stock` with no scoped value.
