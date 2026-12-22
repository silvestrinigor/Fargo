# Design — Entity History topic

## Approach

One normalized model and one shared component, fed by a thin read method on
each existing entity service. This keeps six panes from duplicating the same
markup and state handling, while each service owns the call to its own
generated endpoint.

## Components and files

### 1. Access flags — `Authentication/UserAccessService.cs`
Add, mirroring `CanReadItemEvents`:

```csharp
public bool CanReadArticleEvents        => Has(FargoPermissions.ReadArticleEvents);
public bool CanReadUserEvents           => Has(FargoPermissions.ReadUserEvents);
public bool CanReadUserGroupEvents      => Has(FargoPermissions.ReadUserGroupEvents);
public bool CanReadServiceAccountEvents => Has(FargoPermissions.ReadServiceAccountEvents);
public bool CanReadPartitionEvents      => Has(FargoPermissions.ReadPartitionEvents);
```

Add the matching `FargoPermissions` constants (47, 53, 54, 55, 56; 59 exists)
and `PermissionCatalog` entries if they are not already registered there.

### 2. Normalized model — `Common/HistoryEntry.cs` (new)
```csharp
public sealed record HistoryEntry(
    Guid Guid,
    Guid? ActorGuid,
    int EventType,
    DateTimeOffset? OccurredAt);
```
A one-line summary needs no more than this. `ChangedFields` and item container
details are deliberately omitted (R3 is one line; detail is out of scope).

A `HistoryPage` wraps a page result:
```csharp
public sealed record HistoryPage(
    IReadOnlyList<HistoryEntry> Entries, bool HasNextPage);
```

### 3. Read methods — one per existing service
`ArticleService`, `PartitionService`, `UserService` (users *and* groups),
`ServiceAccountService`, `ItemService`. Each adds:

```csharp
public async Task<HistoryPage> GetHistoryAsync(
    Guid guid, int page, int limit, CancellationToken ct = default)
```

It calls the matching generated endpoint with the entity guid, `sort` =
`-occurredat` (newest first), `page`, `limit`; maps each `*EventDto` to a
`HistoryEntry`; and reports `HasNextPage` from the paged result. Services are
already registered in `Program.cs`; no new registration needed.

For items this replaces the movements call in the History tab. `ItemService`
keeps `GetMovementsAsync` only if something else still uses it; otherwise it is
removed with its `ItemMovement` model and the `/moviments` mapping.

### 4. Shared component — `Components/Shared/EntityHistory.razor` (new)
Parameters:
- `Func<int, Task<HistoryPage>> LoadPage` — the page `n` loader (service method
  bound by the pane).
- `Func<int, string> Label` — maps an event-type int to a localized string
  (the pane passes its entity's label helper).

Responsibilities: lazy first load, progress ring, error state, empty state, the
newest-first list, actor-name resolution via `NameResolver`, and a **Load more**
button while `HasNextPage`. Each line uses the existing actor/name reference
component for restricted/unknown actors and local-time formatting as the
current item History list does.

### 5. Tabs and panes
Add a `History` constant to each tabs holder and a lazy `<FluentTab>`:

| Tabs holder | File |
|---|---|
| `ArticleTabs` | `Articles/ArticleTabs.cs` |
| `PartitionTabs` | `Partitions/PartitionModels.cs` |
| `UserTabs`, `UserGroupTabs` | `Users/UserModels.cs` |
| `ServiceAccountTabs` | `ServiceAccounts/ServiceAccountModels.cs` |
| `ItemTabs` | `Items/ItemModels.cs` (already has `History`) |

Each details pane (`ArticleDetailsPane`, `PartitionDetailsPane`,
`UserDetailsPane`, `UserGroupDetailsPane`, `ServiceAccountDetailsPane`,
`ItemDetailsPane`) gets:

```razor
@if (CanReadHistory)
{
    <FluentTab Id="@XTabs.History" Label="@T["Tab_History"]">
        <div class="fargo-tab-content">
            @if (ActiveTab == XTabs.History)
            {
                <EntityHistory LoadPage="LoadHistoryAsync" Label="XLabels.EventType" />
            }
        </div>
    </FluentTab>
}
```

`CanReadHistory` is passed from the page (`Articles.razor`, etc.) from the
matching `_access.CanRead*Events`, following how `CanDelete` and friends are
already wired. For items, the existing History tab's body is swapped to
`<EntityHistory ...>`.

### 6. Labels
Per-entity event-type label helper beside the existing `ArticleLabels` /
`ItemLabels`, plus `Tab_History` and event-type strings in each `.resx`
(`ArticleText`, `PartitionText`, `UserText`, `ServiceAccountText`, `ItemText`;
`ItemText` already has `Tab_History`). Item event types come from
`Fargo.Core.Events.ItemEventType` (Created, Moved, Lost, Found, Expired,
Consumed, Restored, Fixed, Unfixed, CapacityChanged, PartitionsChanged).

## Data flow

```
Pane (ActiveTab == History)
  -> EntityHistory.LoadPage(page)
       -> Service.GetHistoryAsync(guid, page, limit)
            -> generated /v1/<entity>-events?<entity>Guid=...&sort=-occurredat&page&limit
       <- HistoryPage (entries + HasNextPage)
  -> render lines; NameResolver resolves ActorGuid -> name
  -> "Load more" fetches next page, appends
```

## Error handling
Follow the existing panes: a failed load shows a `StatusMessage` of kind Error;
`NotFoundApiException`/restricted access surface through the same client error
handling the services already use (`FargoApiException`).

## Testing — `tests/Fargo.Web.Tests`
- Service mapping tests per entity: `*EventDto` → `HistoryEntry`, newest-first
  sort, `HasNextPage` propagation (pattern: `ArticleServiceSaveTests`).
- Label tests per entity event type (pattern: `ArticleLabelsTests`).
- `EntityHistory` component tests: lazy load, empty, error, Load-more appends
  (bUnit, following existing component tests).
  - **Deviation (not done):** the solution has no bUnit dependency and no
    existing component tests to follow, so these were skipped to avoid
    introducing a new test framework and pattern. The component's logic is
    exercised manually (Task 10); revisit if bUnit is adopted.

## Risks / decisions
- **Load more vs fixed count** (R5) — open; design assumes Load more.
- **`GetMovementsAsync` removal** — confirm no other caller before deleting.
- Event-type enum value lists must match the API reference tables; verify each
  entity's set when writing labels.
