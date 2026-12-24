# Events bar content plan (Fargo.Web)

Purpose: add a navigation-rail entry, **Events**, that queries the events of
every kind in the system through one filter form. It follows the Entities
screen (`tasks/web_entities_bar_content_plan.md`): filters in the left pane
(where other sections show their tree) and a paginated list of events in the
right pane (where other sections show details).

It is a read-only query screen. Each row names the entity the event happened
to and links to that entity's page; nothing is edited here.

---

## 1. What already exists

- **Seven per-kind event endpoints**, each paged, access-filtered and gated by
  its own permission:

  | Kind | Endpoint | Permission | Subject | Extra filters |
  |---|---|---|---|---|
  | Article | `GET /v1/article-events` | `ReadArticleEvents` | `articleGuid` | |
  | Item | `GET /v1/item-events` | `ReadItemEvents` | `itemGuid` | `correlationGuid` |
  | Stock | `GET /v1/stock-events` | `ReadItemEvents` | `containerGuid` (+ `articleGuid`) | `correlationGuid` |
  | Partition | `GET /v1/partition-events` | `ReadPartitionEvents` | `partitionGuid` | |
  | User | `GET /v1/user-events` | `ReadUserEvents` | `userGuid` | |
  | User group | `GET /v1/user-group-events` | `ReadUserGroupEvents` | `userGroupGuid` | |
  | Service account | `GET /v1/service-account-events` | `ReadServiceAccountEvents` | `serviceAccountGuid` | |

  All of them also take `eventType`, `actorGuid`, `periodStart`, `periodEnd`,
  `sort`, `page` and `limit`.
- **The storage is already unified.** Events use TPT mapping: a base `events`
  table (`guid`, `event_type` = the kind from `Fargo.Core.Events.EventType`,
  `actor_guid`, `occurred_at`) plus one table per kind. A cross-kind query can
  order and page on the base table, the same way `/v1/entities` does over the
  TPT `entities` table.
- **Labels per kind already exist**: `ArticleLabels.EventType`,
  `ItemLabels.EventType`, `StockEventLabels.EventType`,
  `PartitionLabels.EventType`, `UserLabels.UserEventType` /
  `UserGroupEventType`, `ServiceAccountLabels.EventType`.
- **History rendering already exists**: `Shared/EntityHistory` with
  `Common/HistoryEntry` shows one entity's events (type, when, actor name
  through `NameResolver`) with `Shared/Pager`.
- **Access flags already exist**: `UserAccess.CanRead*Events`.
- **Screen shape and filter pattern**: `Pages/Entities.razor`,
  `Entities/EntityFilterForm.razor` (checkbox kinds, Search button, Reset),
  `Pager` with numbered pages. `/v1/entities` with `search` and `types`
  already finds entities of every partitioned kind by name.

The gap is that no endpoint lists events across kinds.

---

## 2. Decisions (confirmed)

1. **A new cross-kind endpoint, `GET /v1/events`.** The API pages over the
   base `events` table, filters each kind by the caller's permissions and
   access, and returns a light row per event. Page numbers, the total count
   and the sort by `occurredAt` are correct across kinds. Merging the seven
   endpoints in the browser was rejected: it cannot give a correct page N or
   total count.
2. **Stock is its own kind in the filter**, next to Item, even though both
   need `ReadItemEvents`.
3. **No partition filter.** Instead, an **entity filter**: the events of one
   chosen entity.
4. **No actor filter** for now. Rows still show who caused each event.
5. **Rows show no kind-specific details** (changed fields, quantities, from/to
   containers, capacity bands) in this version. The row says what happened, to
   what, when and by whom, and links to the entity, whose History topic and
   pages show the rest. The DTO stays light and the same for every kind, and
   no request per row is needed. Two exceptions, because they come for free
   in the row and explain the event: the article of a stock event (a stock
   event names a container and an article), and the correlation, used for
   "Related events". Adding details later means adding nullable fields to the
   DTO, with no change to the query.

---

## 3. API change

- `Application`: `EventsQuery(Pagination, IReadOnlyCollection<EventType>? kinds,
  int? eventType, DateTimeOffset? periodStart, DateTimeOffset? periodEnd,
  Guid? entityGuid, Guid? correlationGuid, Sort? sort)` and its handler.
  - `eventType` is the kind's own event type number and is accepted only with
    exactly one kind (400 otherwise), because the numbers mean different
    things per kind.
  - Kinds the caller lacks the permission for are dropped. When none remain,
    the result is an empty page (not 403), like the Entities query.
  - Access per kind reuses each kind's existing query filter (article and
    partition events by partition access, item and stock events by container
    access, actor events by the actor's partitions). Put these filters behind
    one repository method so the per-kind endpoints and `/v1/events` cannot
    drift.
  - `entityGuid` matches the subject of each kind: article, item, partition,
    user, user group, service account. For stock events it matches the
    container **or** the article, so the events of an article include its
    stock movements and the events of a container include its stock.
  - `correlationGuid` only exists on item and stock events; with it set, the
    other kinds are left out.
  - Sort: `occurredat` (the web app sends `-occurredat`), `kind`.
- `Dto`: `EventSummaryDto(Guid Guid, EventType Kind, int EventType,
  Guid EntityGuid, Guid? ArticleGuid, Guid ActorGuid, DateTimeOffset OccurredAt,
  Guid? CorrelationGuid)`. `EntityGuid` is the subject (the container for a
  stock event); `ArticleGuid` is set only for stock events.
- `RestApi`: `EventEndpoints.MapEventEndpoints` with `kinds` as an array, the
  description style of the per-kind endpoints, the permission rules per kind,
  `.Produces<PagedResult<EventSummaryDto>>`.
- Tests: per-kind access (forbidden kind dropped, partition and container
  access applied), entity filter (stock by container and by article),
  correlation narrows to item and stock, event type with one kind and the 400
  with several, paging and sort across kinds, the endpoint.
- Regenerate the Kiota client (`scripts/generate-http-client.sh`).
- Check query cost on a large `events` table: an index on
  `events (occurred_at, guid)` and the existing subject indexes of each kind.
- Update `docs` (API reference / concepts) for the new endpoint.

---

## 4. Target behavior (Fargo.Web)

- Route `/events`, `MainLayout`, `[Authorize]`. Nav entry **Events** after
  Entities, icon `RegularIcons.Size20.History` (confirm it exists in the
  package), shown when the user has at least one `CanRead*Events` flag.
- **Left pane, filter form** (applied on Search, like Entities):
  - **Kinds**: checkboxes for Article, Item, Stock, Partition, User, User
    group and Service account, only those the user may read, each with its
    entity icon. Empty = all readable kinds.
  - **Event type**: a `FluentSelect` shown only when exactly one kind is
    selected, filled from that kind's labels.
  - **Entity**: one entity, chosen with a search picker (see below) and shown
    as a removable chip with its icon and name. Choosing an entity limits the
    kind checkboxes to the kinds that can have events for it (an article:
    Article and Stock; an item: Item and Stock; a partition, user, user group
    or service account: its own kind).
  - **Period**: from and to, date and time (`FluentDatePicker` +
    `FluentTimePicker`), in the user's local time and sent as UTC. Validate
    from <= to.
  - Search and Reset buttons, as in `EntityFilterForm`.
- **Entity picker** (`Events/EventEntityPicker`): a search field that finds
  articles, items, users, service accounts and user groups through
  `/v1/entities` (`search`, `types`), and partitions by name from the
  partition list the web app already loads (`PartitionService.GetAllAsync`).
  Results show the kind icon and name; restricted entities cannot be chosen.
- **Right pane, results**: newest first, numbered pages (`Pager`), a count
  line. One row per event:
  - kind icon and the event label (from the kind's labels helper),
  - the entity by name through `NameResolver`, linked to its page when one
    exists; for stock events the container and the article. Restricted or
    deleted entities use `Shared/EntityReference` (lock and "Restricted ...",
    never a GUID),
  - when (current culture) and who (actor name, "System" for the system
    actor through `WellKnownActors`),
  - "Related events" on rows with a correlation: it reapplies the filter with
    that correlation and shows it as a removable chip in the filter form.
- States: prompt before the first search, progress ring, error
  `StatusMessage`, "No events match" when empty, no-permission warning.
- **Filter in the URL**: `/events?kinds=..&type=..&entity={guid}&from=..&to=..&correlation={guid}`,
  read with `[SupplyParameterFromQuery]` and written on Search, so a filtered
  view can be linked, reloaded, and reached from "Related events". A URL with
  filters runs the search at once.
- Names load after the rows, in parallel, each row updating when its names
  arrive; one failing name never hides the list.
- Entity pages: a "Show in Events" link in each History topic, to
  `/events?entity={guid}`.

---

## 5. Files

```
Components/Pages/Events.razor                 # route, two panes, URL filter, results
Components/Pages/Events.razor.css
Components/Events/EventFilterForm.razor       # kinds, event type, entity, period, Search/Reset
Components/Events/EventFilterForm.razor.css
Components/Events/EventEntityPicker.razor     # search across /v1/entities and partitions
Components/Events/EventEntityPicker.razor.css
Components/Events/EventResultList.razor       # rows, names, pager, states, related events
Components/Events/EventResultList.razor.css
Events/EventFilter.cs                         # the applied filter, to and from the query string
Events/EventModels.cs                         # EventRow, EventPage, EventKind
Events/EventService.cs                        # wraps V1.Events, maps DTOs to view models
Events/EventLabels.cs                         # kind label, icon, route; dispatch to the per-kind EventType labels
Events/EventHelp.cs                           # HelpTopic texts: Filters, Entity, Results, Related
Resources/EventsText.resx (+ EventsText marker in ResourceTypes.cs)
```

- Register `EventService` as scoped in `Program.cs`.
- `NameResolver`: add the methods missing for items, containers, user groups
  and service accounts, if any.
- `NavMenu.razor`: the gated `FluentNavLink Href="/events"`, `Nav_Events` in
  `LayoutText.resx`.
- History topics of each entity: the "Show in Events" link.

---

## 6. Localization

- `EventsText.resx` with keys `Page_*`, `Filter_*`, `Results_*`, `Kind_*`,
  `Help_*`. Count with `_One` / `_Other` and `L.Plural`.
- Event type labels stay in each kind's resource; `EventLabels` only
  dispatches to them.
- Dates shown in the current culture; dates in the URL and to the API
  invariant and UTC (ISO 8601).
- A new API error code (the event type with several kinds) needs an
  `ApiError_` entry in `ApiErrorText.resx`.

---

## 7. Phased tasks

1. **API**: query, handler with per-kind access, entity and correlation
   filters, endpoint, tests, index check, docs, regenerated client.
2. **Web data**: `EventService`, models, `EventLabels`, `NameResolver`
   additions.
3. **Filter form**: kinds, event type, period, validation.
4. **Entity picker**: search across entities and partitions, chip, kinds
   limited by the chosen entity.
5. **Results list**: rows, names in parallel, pager, states, related events.
6. **Page and nav**: `Events.razor`, URL filter, `NavMenu` entry, "Show in
   Events" links.
7. **i18n and help**: resources, help texts in line with `docs/concepts`.
8. **Verify**: `dotnet build` with no new warnings, API and `ResourceTests`
   tests, the grayscale scan from the skill checklist, light and dark modes,
   restricted entities, paging across kinds, URL filters.

---

## 8. Follow-ups (out of scope)

- Actor filter (needs a users and service accounts picker).
- Kind-specific details in the rows (changed fields, quantities, from/to
  containers, capacity bands), as nullable fields of `EventSummaryDto`.
- Export of the results.

---

## 9. Status: implemented

Done across the stack, built clean (solution: 0 errors) with the application,
web and REST-API test suites green and the grayscale scan clean:

- **API.** `GET /v1/events` (`EventEndpoints`), `EventsQuery` + handler
  (per-kind permission narrowing, correlation limited to item and stock, the
  single-kind rule for `eventType`), `EventSummaryDto`, `IEventQueryRepository`
  and `EventRepository` (one `UNION ALL` across the seven event tables, each
  access-filtered as its own list), a new error code
  `Request.EventTypeNeedsSingleKind`, DI wiring, and the regenerated Kiota
  client.
- **Web.** `/events` page with the two-pane layout, URL-query filter state and
  "Related events"; `EventFilterForm` (kinds, event type, entity, period),
  `EventEntityPicker`, `EventResultList`; `EventService`, `EventFilter`,
  `EventModels`, `EventLabels`, `EventTypeText`, `EventHelp`; the `Events`
  marker and `EventsText.resx`; `Nav_Events` and the gated nav link; the new
  `ApiError_` entry.
- **Tests.** `EventsQueryHandlerTests` (access, correlation, the event-type
  rule, forwarding) and `EventQueryTests` (cross-kind union, entity filter,
  period, single-kind event type; needs the Postgres fixture like its peers).
- **Docs.** Regenerated `docs/web-api/reference/fargo.swagger.json`.

Deliberate changes from the draft above:

- **A default timeline, no "choose filters" prompt.** The results pane shows
  the latest events straight away (every readable kind, newest first), which
  fits a timeline better than an empty prompt. Filters narrow it.
- **Date-granularity period.** The project has no time picker component, so the
  period uses `FluentDatePicker` (the "to" date covers its whole local day).
  Time-of-day is a follow-up.
- **`FluentRadioGroup` for the event type**, since `FluentSelect` is not used
  anywhere in the web project.
