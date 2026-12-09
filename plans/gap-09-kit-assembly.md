# GAP-09a: kit and pack assembly and disassembly

Status: phase 0 committed; phase 1 complete (1a, 1b, 1c committed). Phases 2 and 3
are committed as a WIP checkpoint. Phase 4 (assembly in the application) is
implemented and building: `ArticleAssembleCommand`, `ArticleDisassembleCommand`
(transactional and idempotent), `IAssemblyRepository` and the assembly queries,
the `ItemDeleteCommand` rules for consumed items, the resolver entries, and Core
repository additions (`GetEventNetQuantityAsync`, the per-article/container
advisory lock, `GetAssemblableItemsAsync`, `GetConsumedComponentsAsync`).
Handler tests and Postgres tests cover them. Phase 5 (API and clients) is implemented:

- REST: `POST /v1/articles/{guid}/assemble` and `/disassemble`, `GET /v1/assemblies` and `/v1/assemblies/{guid}`; handlers registered in `ArticleServiceCollectionExtensions`.
- `Fargo.RestApi.json`, the swagger file and the Kiota client are regenerated.
- CLI: `fargo article assemble|disassemble` and `fargo assembly list|get`; the CLI reference (`article.md`, new `assembly.md`) is regenerated and the enum mirrors in `EnumFormatting` are updated.
- MCP: `fargo_articles_assemble`, `fargo_articles_disassemble`, `fargo_assemblies_list`, `fargo_assemblies_get`.
- Docs: web API overview and idempotency pages, permissions, and a concepts section.

Phase 6 is implemented except for a live run of the workflow scenario:

- Messaging: `article-item.consumed`/`produced` and `item.consumed`/`restored` come from the generic event naming; the stock data carries `operationGuid` and the item data the containers. No schema version bump (keys are additive). `ArticleItemEventDto` now exposes `operationGuid`. Outbox and realtime tests cover them.
- SQL: `events/assemblies.sql` and `items/kit-genealogy.sql`.
- Workflow: `StockCalculationScenario` has entity-tracked and event-tracked assembly steps. **Not yet run against a live instance.**
- Docs: events, domain model, integration events, concepts. `FEATURE-GAPS.md` GAP-09 now covers returns only.

Phase 7 (lost figures) is implemented:

- `ArticleInventoryDto` has `lost` next to `active` plus `activeMass`/`lostMass`/`activeVolume`/`lostVolume` (stock times the article's unit figures). The entity and event queries, live and at an instant, walk with an `in_lost` flag relative to the scope.
- `item_container_metrics` gains `direct_lost_mass_in_grams` and `direct_lost_volume_in_cubic_millimeters` (migration `LostMassAndVolume`, which marks every container for recalculation). Container usage reports `mass.lost` and `volume.lost`. A lost sub-container now drops out of the active mass of the containers above it, and its mass counts as lost.
- API, Kiota client, CLI (`article inventory`, `item usage`), MCP, SQL (`container-metrics.sql`), docs and the workflow scenario are updated. `ItemContainerInventoryDto` (per-article counts of a container) was left with `totalCount` only.

The workflow scenario steps for assembly and lost figures have not been run against a live instance.

**Done except for a live run of the workflow scenario.** Notes from phase 4:

- Assembly reads reuse `ActionType.ReadArticleItemEvents`; no new permission.
- Explicit component and kit item picks must be directly inside the source
  container. Entity-tracked assembly of several units checks the container's
  per-article maximum quantity per kit item against the saved count only, so a
  multi-unit assembly can exceed that limit by up to the unit count.
- Both commands take the per-article/container advisory lock for entity-tracked
  stock too, so two assemblies cannot pick the same items.
- `ContainedItem` now carries the item status; the delete command skips consumed
  components when it writes stock events.
GAP-09 in `FEATURE-GAPS.md` covers two features. This plan covers only the first:

- **9a, assembly and disassembly:** consume components to build kits and packs, and break them back into components.
- **9b, returns (RMA):** left out. Returns need outbound orders and customers to return against (GAP-01 and GAP-06),
  which do not exist yet. It becomes a separate gap.

## What exists today

- **Definitions only.** `Article.KitComponents` (`ArticleKitComponent`: kit, component, quantity) and `Article.Pack`
  (`ArticlePack`: pack, source article, quantity) are definitions. Nothing turns components into a kit.
- **Two stock models** (`ArticleTrackingMode`):
  - **Entity-tracked:** one `Item` per unit.
  - **Event-tracked:** the net of `ArticleItemEvent` quantities per container. Direction comes from the origin and
    destination containers, not from the event type.
- **Pattern to follow.** `SupplyOrderReceiveCommand` writes stock in one transaction for both tracking modes, is
  idempotent and checks container capacity. `ArticleItemEventCreateCommand` shows the stock lock and the retention
  horizon check.
- **No stock check.** Nothing stops event-tracked stock from going negative: a `Removed` event never checks what is on
  hand. Assembly must check, or kits could be built from stock that is not there.
- **Lost items today.** Marking an item lost takes it out of its container (`LostFromContainerGuid` keeps the origin),
  and a lost item cannot be moved until it is found. What is inside a lost container stays inside it.
- **Inventory queries** (`ArticleRepository`, `ItemRepository`, `ContainerMetricsCalculator`,
  `ContainerMetricsRepository`):
  - Per container, nested containers, and past date with containers: only count items whose container is in the set.
    The nested walks only descend into container-type articles.
  - Article total, now: counts every item row of the article, whatever its container or status.
  - Article total, past date: counts every item with a container-history period covering that date, including
    periods with no container.
  - None of them filter by status.
- **Triggers.** The container-history trigger and the container metrics trigger react only to changes of
  `items.parent_item_container_guid`, which has cascade delete.

## Decisions agreed

1. **Same tracking mode.** A variation, pack or kit has the same tracking mode as its source article. A kit's
   components all share that mode. Assembly then has two paths only: everything entity-tracked, or everything
   event-tracked.
2. **Packs** are kits with a single component, so the same two operations pack and unpack.
3. **Both directions, whole kits.** Many components become a kit (assembly), and a kit becomes its components
   (disassembly), for one or several kits per call. Partial disassembly and swapping a component are not in scope.
4. **New event types** instead of reusing `Removed` and `Added`, so history shows the stock went into a kit:
   - `ArticleItemEventType.Consumed = 8`: stock out of a container, into an assembly or disassembly.
   - `ArticleItemEventType.Produced = 9`: stock into a container, from an assembly or disassembly.
   - Value 7 is retired and must not be reused.
5. **Event-tracked kits.** Assembly writes a `Consumed` event per component and a `Produced` event for the kit.
   Disassembly does the reverse. Nothing is deleted.
6. **Entity-tracked kits: the components live inside the kit item.**
   - The kit item is created like any item: `ProducedAt` comes from the request (or is empty), so its expiry is
     `ProducedAt` plus the kit article's shelf life. Its partitions come from the request.
   - Assembly creates the kit item. Each component item gets the new status `ItemStatus.Consumed = 3`, and its
     container becomes the kit item. A kit is not a container-type article, so Core allows this only on the consume
     path.
   - The component's location then follows the kit (component → kit → wherever the kit is).
   - The nested container walks only descend into container-type articles, so they never reach inside a kit.
   - Consumed items are read-only: they cannot be moved, re-partitioned, lost, found, edited or deleted. The expiry job
     skips them. The only way a consumed item changes is the disassembly of its kit, which restores it. Moving the kit is
     not a move of its components: they stay inside it, so their location follows the kit.
   - **Same principle as lost items:** the item only carries its status. When it was consumed and which container it
     came from are in its `Consumed` event, not in columns on the item.
7. **Deleting.**
   - A consumed item cannot be deleted directly.
   - Deleting a kit item deletes its consumed components through the existing container cascade, including those of
     kits nested inside it. No new link field is needed.
   - Deleting the shelf a component came from does not touch it, because the component is inside the kit.
   - An article still cannot be deleted while it has any item: active, lost or consumed. This rule does not change.
     Deactivation is the way to retire an article.
8. **Disassembly of an entity-tracked kit.**
   - If the kit item was assembled by Fargo, its component items become `Active` again, in the destination container.
   - If not (for example, it was received as a finished kit), new component items are created.
   - The kit item is then deleted.
   - Disassembly is rejected when any component article is inactive, as for any new stock.
9. **Lost items stay in their container.** "Lost" means missing and not yet confirmed gone.
   - **Losing an item never changes its container,** and **finding it keeps its current position.** Where it is and
     whether it is lost are independent: moving a lost item does not change its lost status.
   - Moving the container carries the lost item with it.
   - **They do not count:** not in stock counts, mass, volume, capacity checks or the allowed-article limits.
   - **They can be moved** like any item, by the normal move commands: out of the container once confirmed gone, or
     into another container. The normal move rules still apply (allowed articles, capacity when enforced). This removes
     the two lost-item checks in `Item`.
   - **No `LostFromContainerGuid` column.** Where an item was lost is recorded in its `Lost` event (the container it
     was in at that moment), not on the item. The column, and the "found into a destination" logic that used it, are
     removed.
   - **Deleting the container deletes them,** as for anything inside it.
   - **Event-tracked lost stock does not change:** a `Lost` event already takes the quantity out of the container, mass
     included, which matches this rule.
   - **Only the item that is lost gets the `Lost` status.** Losing a container marks only that container. The items
     and event-tracked stock inside keep their own status and quantities, and no event is written for them.
   - **Everything inside a lost container counts as lost,** nested containers included, in any query that starts above
     the lost container. The queries work this out (see "Lost containers in queries" below). There is no stored flag for
     it.
   - **Finding a lost container clears only its status,** and everything inside counts again. An item that was lost on
     its own keeps its own `Lost` status and stays lost.
   - **Taking an item out of a lost container** makes it count again, with no found step.
   - **A lost kit item** marks only the kit. Its consumed components stay `Consumed`.
   - **Expiry notices continue for lost items.** Items with their own `Lost` status, and items inside a lost container,
     still get their expiry notice, and the `Expired` event says which of the two applies. Today the expiry job skips
     lost items (`ItemRepository.TakeExpiredAsync` takes only `Active` items).
10. **Counting by status.** First, stock, mass and volume figures report **active only** (phases 1 to 6). Phase 7 adds
    the lost figure, now and at a past date (with the status the item had at that date):
    ```json
    { "active": 10, "lost": 2 }
    ```
    - `totalCount` in `ArticleInventoryDto` is replaced (an API change): by `active` in phase 1, and `lost` is added in
      phase 7.
    - Capacity checks, capacity bands and allowed-article limits use `active` only.
    - **Lost, entity-tracked:** items with their own `Lost` status, plus active items inside a lost container below the
      scope.
    - **Lost, event-tracked:** the lost balance (`Lost` minus `Found` quantities), plus the net stock inside lost
      containers below the scope.
    - **No consumed figure,** for either tracking mode. Consumed items and quantities are simply not active stock.
11. **Mass and volume by status** (phase 7; until then, active only): active and lost, for containers and for one
    article.12. **Item lists** hide lost and consumed items by default, including items inside a lost container below the scope
    (see "Lost containers in queries"). Asking for that status shows them. Each item in a result says whether it is
    inside a lost container, computed by the query. The flag is absolute: true when any container above the item is
    lost, whatever query returned it. It explains why an item whose own status is `Active` is not counted, and shows
    stock placed into a lost container. The query walks up each returned item's container chain (a few primary-key
    lookups per item); stock totals never compute it.
13. **No double-counted stock events for lost items.** The `Lost` event already took the item out of stock. Moving or
    deleting an item with its own `Lost` status writes only an item history event (`ItemEvent`), not a stock event. A
    container delete follows the same rule for such items inside it. Items that are only inside a lost container never
    left stock in the event stream, so moving them writes the normal stock events.
14. **Event-tracked lost stock is found where it was lost.** This is about quantities lost on their own with a `Lost`
    event, not stock inside a lost container. A `Found` event names the container the quantity was lost in, and never
    more than that container's lost balance. Recording it found in another container is a found event followed by a
    move. A per-article, per-container lock makes concurrent `Found` events respect the balance.
    **Descoped (not implemented).** The balance check guards against finding more than was lost, a misuse that is not a
    regression versus today's behaviour. Without it, retention's separate lost opening balance (which only existed to
    keep the check correct across compaction) is dropped too; compaction keeps folding `Lost`/`Found` into the net
    opening balance, which stays correct for active stock.
15. **Finding an item may exceed container limits.** A found item stays where it is, even if the container was refilled
    while it was lost. It was physically there all along, so this is allowed; the metrics show the container as over
    capacity. The same applies when a lost container is found.

### Lost containers in queries

There is no stored "inside a lost container" flag: every query works it out.

**The rule: a container's lost status only matters below the container the query starts from** (the scope). The
scope container itself, and everything above it, is not considered. Queries only walk down from the scope, never up.

- **Querying a lost container:** what is inside it counts as active. So does what is inside a container that sits in
  a lost container, when you query from that inner container.
- **Querying a container above a lost container** (counts for a container and its nested containers, now and at a past
  date): the walk stops at the lost container, so nothing inside it is counted.
- **Items with their own `Lost` status** never count, in any scope.
- **Whole-article figures** (the article total, event-tracked totals) and **item lists** with no container: the scope
  is everything, so the subtrees of all lost containers are excluded. The query starts its walk from the lost
  containers, which are normally few, and walks down to the items and containers below them, instead of walking up from
  every item.
- **Item lists for a container:** the same rule as the counts, from that container.
- **Past date:** the same, using the status each container had at that date in the container history.
- **Placing items into a lost container is allowed,** directly or into a container inside one. The item, or the
  event-tracked stock, then counts as lost like everything else inside, until the container is found or it is taken
  out. This removes the existing checks in `Item.PlaceInsideContainer` and in the container checks of the
  `ArticleItemEvent` factories. An item in a result says whether it is inside a lost container (decision 12), so
  stock placed there by mistake can be spotted.
- **Container metrics:** a lost container drops out of its parent's figures, its subtree included. Its own figures for
  its contents are still calculated.
- **Integration events:** losing a container writes one `Lost` event, for the container. Stock inside does not leave
  in the event stream. The integration event docs say that the contents of a lost container count as lost.

## Phases

### In every phase

Each phase ships as its own commit and is not done until all of these are checked:

1. **Tests:** Core unit tests, Application handler tests, and Postgres tests (`Fargo.Infrastructure.Tests`) for what
   the phase changes. The full test suite passes, including the Docker-based tests.
2. **Clients:**
   - When the API changes: regenerate `Fargo.RestApi.json` (build the API), the swagger file
     (`scripts/generate-rest-api-docs.sh`) and the Kiota client (`scripts/generate-http-client.sh`).
   - CLI: commands, options, output and help text. Regenerate the CLI reference (`scripts/generate-cli-docs.sh`).
   - MCP: tools, results and tool descriptions.
3. **Documentation:** the concept pages (`docs/concepts`), the server pages (`docs/server`), the web API pages
   (`docs/web-api`), and the XML comments of what changed.
4. **SQL scripts** in `scripts/sql` that read what changed. `SqlHelperTests` passes.
5. **Workflow test:** the stock calculation scenario below is extended for the phase and passes against a running
   instance.

### Workflow scenario: stock calculations

A new scenario in `tests/Fargo.WorkflowTest`, `StockCalculationScenario`, with its own switch
(`Workflow:RunStockCalculationScenario`). It runs against a live instance through `Fargo.Client`, like the other
scenarios, and checks the stock, mass and volume figures after each step, for both tracking modes.

**Setup:**
- Articles with known mass and dimensions: an entity-tracked article, an event-tracked article, and container
  articles with a maximum mass and volume.
- A container tree: warehouse → shelf → box, so nested figures can be checked.

**Checks after each step,** for the scenario's articles and containers:
- Article inventory (`active`), for the article and for each container, with and without nested containers.
- Container mass and volume (usage), and the capacity band.
- Inventory at a past date, taken before the step.
- Item location and movement history of the items involved.

**Steps, added phase by phase:**
- **Phase 0:** the baseline. Create items and stock in the tree, move them, remove them, and check every figure. Check
  the tracking-mode rule: creating a variation, pack or kit with a different mode is rejected with a 400.
- **Phase 1:** losing and finding.
  - Lose an item: it stays in its container and drops out of the stock, mass and volume figures.
  - Move a lost item, then find it where it is.
  - Lose a container: everything inside drops out of the figures of the containers above it, but shows as active
    when querying the lost container itself.
  - Place an item and event-tracked stock into the lost container: they count as lost.
  - Take an item out of the lost container: it counts again.
  - Find the container: everything inside counts again, except an item that was lost on its own.
  - Event-tracked stock: lose a quantity, find it in the same container, and check that finding it in another
    container, or more than was lost, is rejected.
  - Past-date figures across all of these steps.
- **Phases 2 to 6:** assembly and disassembly.
  - Assemble entity-tracked and event-tracked kits: the components drop out of the figures, and the kit counts in
    the destination, with its own mass and volume.
  - Move the kit: its components move with it and stay out of the figures.
  - Disassemble: the components count again in the destination, and the kit is gone.
  - Delete a kit item: its components are deleted with it.
  - Assembling with too little stock is rejected.
- **Phase 7:** the `lost` figures next to `active`, for each of the phase 1 steps.

### Phase 0: the tracking-mode rule (its own commit, before the rest)

1. **Core:** `Article.NewArticleVariation`, `NewArticlePack` and `NewArticleKit` take the mode from the source article.
   A kit's components must all have the same mode.
2. **Application:** `ArticleCreateCommand` returns a 400 naming the mismatch when the client sends a different
   `trackingMode` for one of these types.
3. **Clients:**
   - The request field and its OpenAPI description say that `trackingMode` is taken from the source for variations,
     packs and kits. Regenerate the OpenAPI document, the swagger file and the Kiota client.
   - CLI `fargo article create`: update the help text of the tracking-mode option, and check that the examples do not
     create a mismatch. Regenerate the CLI reference.
   - MCP article creation tool: update its description and parameters the same way.
4. **Documentation:** `docs/concepts/articles-and-items.md` (article types and tracking modes) and the web API page for
   creating articles.
5. **Tests:**
   - Core tests for each article type: the mode is inherited, and a kit with mixed component modes is rejected.
   - Handler tests for the 400.
   - Check the existing tests for variations, packs or kits created with a different mode, and fix them. Of the
     workflow and simulation drivers, only `ArticlePropertiesScenario` creates such articles; the unit and handler
     tests need the same check.
   - The baseline steps of the stock calculation scenario.
6. **SQL script:** `scripts/sql/articles/tracking-mode-mismatches.sql`, listing existing variations, packs and kits
   whose mode differs from their sources. They stay as they are, but cannot be assembled.
### Phase 1: the lost-item model (its own commit, before assembly)

This changes existing behavior, so it ships and is tested on its own.

> **Split into 1a, 1b and 1c during implementation.** Phase 1a (done, committed)
> is the item-level lost model: a lost item keeps its container and position;
> counts, mass and volume exclude it by its own status; it can still be moved,
> placed or deleted; a fixed item can be marked lost; found keeps the position
> and takes no destination; moving or deleting a lost item writes no stock event;
> `LostFromContainerGuid` is dropped and `items/lost.sql` reads the lost-from
> container from the latest `Lost` event; `ArticleInventoryDto.totalCount`
> becomes `active`; `item_parent_container_history` gains a status-aware trigger;
> lost items still get expiry notices.
>
> Phase 1b (done, not yet committed) is lost-container propagation in the queries
> and clients: the place-into-a-lost-container guards are removed from
> `Item.PlaceInsideContainer` and the `ArticleItemEvent` Added/Moved/Found
> factories; every stock query (`ArticleRepository`, `ItemRepository`, live,
> past-date and event-net) excludes items inside a lost container's subtree while
> the queried scope itself still counts; the `ItemDto.insideLostContainer` flag is
> computed and exposed through REST, the Kiota client, the CLI `item get` output
> and the MCP item result; item lists hide items inside a lost container by
> default; the concepts doc and the stock-calculation workflow scenario cover it;
> Postgres tests in `LostItemsPersistenceTests` cover it (item 4 and the
> lost-container parts of item 11).
>
> Phase 1c (done) is the expiry-event lost flags (item 9) and the lost-container
> filters in the SQL helper scripts (item 12). The `Expired` item event records
> `expiredWhileLost` and `expiredInsideLostContainer`, and the `item.expired`
> notification carries them.
>
> **Descoped (decision 14):** the event-tracked found-balance check (item 7) and
> retention's separate lost opening balance per container (item 8). The check
> would reject a `Found` of more event-tracked stock than a container had lost;
> it is a guard against misuse, not a regression (today's code does not check it
> either). Item 8 existed only to keep that check correct across compaction, so
> it is dropped with it; compaction keeps folding `Lost`/`Found` into the net
> opening balance, which stays correct for active stock.

1. **Core:** `Item.SetLost` keeps the container and only sets the status. Found sets the status back and keeps the
   current position. Remove the two lost-item move checks. Remove `Item.LostFromContainerGuid`; the `Lost` event keeps
   the container the item was lost in.
2. **Losing and finding a container:** only the container's status changes, with one `Lost` or `Found` event. Its
   contents are handled by the queries (see "Lost containers in queries").
3. **Status in the history:** add a `status` column to `item_parent_container_history`. The history trigger opens a
   new period on every status change, not only on container changes.
4. **Queries:** count only active items that are not inside a lost container, in every count, mass and volume query
   (`ArticleRepository`, `ItemRepository`, `ContainerMetricsCalculator`, `ContainerMetricsRepository`), and in capacity
   checks and limits, following "Lost containers in queries". `ArticleInventoryDto.totalCount` is replaced by `active`.
   The past-date queries use the statuses at that date. Item lists hide lost items, and items inside a lost container,
   by default, with a `status` filter to show them.
5. **Container metrics trigger:** also fire on status changes, so the figures are recalculated when an item is lost or
   found.
6. **Stock events of lost items (decision 13):** moving or deleting a lost item writes no stock event.
7. **Event-tracked found (decision 14):** `ArticleItemEventCreateCommand` checks that a `Found` event names a container
   with enough lost balance, under a per-article, per-container lock.
8. **Retention:** compaction folds `Lost` and `Found` events into one net opening balance per container, which would
   erase the lost balance that decision 14 depends on. Compaction keeps a separate lost opening balance per container.
9. **Expiry notices:** `TakeExpiredAsync` takes every item that is not `Consumed`. The `Expired` item event records
   whether the item had its own `Lost` status and whether it was inside a lost container (absolute, computed by the
   job's query), so the integration and realtime notifications can say so.
10. **Existing data:** the migration drops `items.lost_from_container_guid` with no data step (development data only).
   Items already lost stay loose with the `Lost` status, which is still valid under the new rules.
11. **API, CLI, MCP:**
   - Show the status next to the container.
   - `ItemSetLost`: the found command no longer takes a destination (`ItemSetLostDto.ParentItemContainerGuid`), and the
     inbox `ItemFound` payload drops the same field.
   - Remove `lostFromContainerGuid` from `ItemDto`, the OpenAPI document and Kiota client, the CLI `item get` output
     and the MCP item result. Clients read where an item was lost from its `Lost` event.
   - Add to `ItemDto` whether the item is inside a lost container (decision 12).
   - Rename `totalCount` to `active` in the inventory results: `ArticleInventoryDto`, the OpenAPI document and Kiota
     client, the CLI and MCP inventory output, the workflow test and the docs.
   - Update the MCP item tool description, which says that a lost item is in no container.
12. **SQL scripts:** add the status filters to the item scripts (`items/container-contents.sql`,
   `items/container-tree.sql`, `items/by-article.sql`, `items/container-metrics.sql`,
   `articles/items-per-article.sql`, `items/lost.sql`). `items/lost.sql` reads where the item was lost from its latest
   `Lost` event instead of the dropped column.
13. **Tests:** Core, handler and Postgres tests for counts, mass, volume, past-date counts, moving a lost item, losing
   and finding a container (with nested containers, items lost on their own inside it, and event-tracked stock inside
   it), taking an item out of a lost container, placing an item or stock into a lost container (it counts as lost),
   deleting a container with lost items, and expiry notices for lost items and items inside a lost container.

### Phase 2: assembly in Core

1. **Enum values,** additions only:
   - `ItemStatus.Consumed = 3`.
   - `ArticleItemEventType.Consumed = 8`, `Produced = 9`.
   - `ItemEventType.Consumed = 8`, `Restored = 9`, for the item history.
   - `ActionType.AssembleArticle = 61`.
   - `AuditLogType.ArticleAssemble = 106`, `ArticleDisassemble = 107` (106 to 199 are free in the articles range).
2. **`Item`:**
   - `Consume(kitItem)`: sets the status, and places the item inside the kit item, which is allowed only here. No new
     field: the time and source container are in the `Consumed` event.
   - `Restore(container)`.
   - A guard that blocks every other change to a consumed item.
3. **`Assembly`:** a new record with the direction, kit article, quantity, source and destination container, time and
   actor. It groups the events of one operation. This matters for event-tracked kits, where no item ties the events
   together.
4. **`ArticleItemEvent`:** factories for `Consumed` and `Produced`, for quantities and for items. Each event carries
   the assembly GUID as its `operation_guid`. A consumed component's stock event leaves the source container.
5. **Assembly rules:**
   - The article is an active kit or pack, with the same tracking mode as its components.
   - **Only the own status of the items changed is checked, never a container's status.** A kit item is disassembled
     when its own status is `Active`, wherever it is, even inside a lost container.
   - The quantity is positive, and a whole number for entity-tracked stock.
   - The source and destination are containers.
   - Only items whose own status is `Active` are consumed, and never a container item that still has contents. The
     source and destination containers are not checked for lost: stock taken from inside a lost container is consumed
     like any other, and a kit placed into one counts as lost.
6. **Tests:** both modes, both directions, every rule.

### Phase 3: assembly in persistence

1. **Migration:**
   - The `assemblies` table.
   - `article_item_events.operation_guid`, the id shared by the events of one operation. For an assembly, it is the
     assembly's GUID.
   - New rows in the lookup tables.
   - An index on `items(article_guid, status)`.
2. **Triggers:**
   - Consuming a component changes its status and moves it into the kit in one update. The history trigger opens one
     period (the kit, `Consumed`), not two.
   - The container metrics trigger marks only the container the component left, not the kit.

3. **Stock check:**
   - A query for an event-tracked article's net stock in one container.
   - An advisory lock per article and container, held until commit, so two assemblies cannot both use the same stock.
4. **Retention:** check that the net-stock and past-date queries, and retention compaction, treat `Consumed` and
   `Produced` by their direction.
5. **Expiry job:** skip consumed items (already covered by phase 1, which takes every item that is not `Consumed`).
6. **Tests:** Postgres tests for the migration, the cascade delete through the kit, the lock and the inventory counts.

### Phase 4: assembly in the application

1. **`ArticleAssembleCommand`:**
   - Transactional and idempotent, with `EnforceMaxMass` and `EnforceMaxVolume`.
   - The event time is always the current time, so the retention cutoff is never crossed.
   - Holds the shared stock lock of every article involved, as `ArticleItemEventCreateCommand` does.
   - **Event-tracked kit:** check that the source container holds enough of each component, then write the `Consumed`
     events and one `Produced` event.
   - **Entity-tracked kit:** for each unit, pick the component items, either the GUIDs the caller gives or the
     soonest-expiring active items directly in the source container. Create the kit item, consume the components into
     it, and write the item and stock events.
2. **`ArticleDisassembleCommand`:**
   - **Event-tracked kit:** check the kit stock in the source container, then write `Consumed` for the kit and
     `Produced` for each component.
   - **Entity-tracked kit:** for each kit item, restore its components into the destination container, or create new
     ones when it was not assembled by Fargo. Then delete the kit item.
3. **`ItemDeleteCommand`:** rejects a consumed item, and its "contained item deleted" events skip consumed items, which
   are not stock.
4. **Permissions:** `AssembleArticle`, plus the existing access checks on every article, container and item involved.
5. **Queries:** `GetAssembly` and `ListAssemblies`, filtered by partition.
6. **Tests:** missing stock, idempotent replay, capacity limits, explicit and automatic item picks, restoring
   components on disassembly.

### Phase 5: API and clients

1. **API:**
   - `POST /v1/articles/{guid}/assemble`
   - `POST /v1/articles/{guid}/disassemble`
   - `GET /v1/assemblies` and `GET /v1/assemblies/{guid}`
2. Regenerate `Fargo.RestApi.json`, the swagger file and the Kiota client.
3. **CLI:** `fargo article assemble` and `fargo article disassemble`, and a new `fargo assembly` group with `list` and
   `get`. Regenerate the CLI reference (`scripts/generate-cli-docs.sh`).
4. **MCP:** tools for assembling, disassembling, and listing and reading assemblies.

### Phase 6: messaging, docs and tests

1. **Messaging:** integration event names for `Consumed` and `Produced`, and the realtime notification rules for them.
   Inbox message types are left out until a producer needs them.
2. **Docs:** `docs/concepts/articles-and-items.md`, the domain model, the web API pages, and the item status and
   deletion rules.
3. **SQL scripts:** `events/assemblies.sql`, and `items/kit-genealogy.sql` (what a kit item was built from: the items
   inside it).
4. **Workflow scenario:** the assembly steps of the stock calculation scenario.
5. **`FEATURE-GAPS.md`:** mark GAP-09 done for assembly, and add a new gap for returns.

### Phase 7: lost figures (after assembly ships)

1. **Inventory:** add `lost` next to `active` in `ArticleInventoryDto`, now and at a past date (decision 10).
2. **Lost:** for entity-tracked articles, items with the `Lost` status plus active items inside a lost container below
   the scope. For event-tracked articles, the lost balance plus the net stock inside lost containers below the scope.
3. **Mass and volume** (decision 11): new `item_container_metrics` columns for lost mass and volume, and the same split
   for figures about one article.
4. **API, CLI, MCP, SQL scripts and docs** show the new figures.
5. **Tests** for each figure, now and at a past date, and the workflow scenario.
## Behavior changes to note in the release

- Creating a variation, pack or kit with a tracking mode different from its source fails.
- Marking an item lost no longer takes it out of its container, and finding it keeps it where it is. A lost item can be
  moved, and it no longer counts in stock, mass or volume.
- `lostFromContainerGuid` is removed from items. The found command and the inbox `ItemFound` message no longer take a
  destination.
- Item lists no longer show lost items by default.
- Inventory figures report `active` instead of `totalCount` (and later `lost`, in phase 7).
- Moving or deleting a lost item no longer writes a stock event.
- Event-tracked stock is found in the container it was lost in, up to that container's lost balance. This includes
  inbox `ItemEventFound` messages: a producer that records stock found in another container starts getting
  rejections.
- Losing a container marks only the container. Everything inside it counts as lost until it is found or taken out, in
  any query that starts above it; a query that starts from the lost container shows its contents as active.
- Items and stock can be placed into a lost container; they then count as lost.
- Assembly and disassembly check only the own status of the items they change, never whether a container is lost.
- Lost items, and items inside a lost container, now get expiry notices, which say that the item is lost.

## Open questions

None.

Answered:

- Consumed figures: not reported, for either tracking mode (decision 10).
- Expiry notices: lost items, and items inside a lost container, keep getting them, with the lost information
  (decision 9).
- The "inside a lost container" flag on item results is absolute (decision 12).
- Items already lost when phase 1 ships: no data migration; the column is dropped and they stay loose.
- Inventory figures: `active` replaces `totalCount` (decision 10); `lost` comes in phase 7.
- Event types: `Consumed` and `Produced` only.
- Mass and volume: active and lost (decision 11).
- Lost containers: only the container gets the `Lost` status; its contents count as lost because a container above
  them is lost, worked out by the queries with no stored flag (decision 9, "Lost containers in queries").
- Kit item expiry: from the `ProducedAt` in the request, or none (decision 6).
- Kit item partitions: from the request (decision 6).
- Disassembly with an inactive component article: rejected (decision 8).