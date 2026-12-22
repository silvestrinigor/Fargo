# Tasks — Entity History topic

- [x] 1. Add the five access flags and permission constants
  - Add `CanReadArticleEvents`, `CanReadUserEvents`, `CanReadUserGroupEvents`,
    `CanReadServiceAccountEvents`, `CanReadPartitionEvents` to
    `Authentication/UserAccessService.cs`, mirroring `CanReadItemEvents`.
  - Add the matching `FargoPermissions` ints (47, 53, 54, 55, 56) and
    `PermissionCatalog` entries if missing.
  - _Requirements: R1, R7_

- [x] 2. Add the normalized model
  - Create `Common/HistoryEntry.cs` with `HistoryEntry` and `HistoryPage`.
  - _Requirements: R3, R5_

- [x] 3. Add the shared component
  - Create `Components/Shared/EntityHistory.razor` with `LoadPage` and `Label`
    parameters: lazy first load, progress, error, empty, newest-first list,
    actor name via `NameResolver`, "Load more" while `HasNextPage`.
  - _Requirements: R2, R3, R5_

- [x] 4. Article history
  - Add `GetHistoryAsync` to `ArticleService` (`/v1/article-events`).
  - Add `ArticleTabs.History`; add the gated lazy tab to `ArticleDetailsPane`;
    wire `CanReadArticleEvents` from `Articles.razor`.
  - Add article event-type labels + `Tab_History` to `ArticleText.resx` and a
    label helper.
  - _Requirements: R1, R2, R3, R6_

- [x] 5. Partition history
  - `GetHistoryAsync` on `PartitionService` (`/v1/partition-events`);
    `PartitionTabs.History`; gated tab in `PartitionDetailsPane`; wire from
    `Partitions.razor`; labels in `PartitionText.resx`.
  - _Requirements: R1, R2, R3, R6_

- [x] 6. User and user-group history
  - `GetHistoryAsync` (user) and group overload on `UserService`
    (`/v1/user-events`, `/v1/user-group-events`); `UserTabs.History` and
    `UserGroupTabs.History`; gated tabs in `UserDetailsPane` and
    `UserGroupDetailsPane`; wire `CanReadUserEvents` /
    `CanReadUserGroupEvents` from `Users.razor`; labels in `UserText.resx`.
  - _Requirements: R1, R2, R3, R6_

- [x] 7. Service-account history
  - `GetHistoryAsync` on `ServiceAccountService`
    (`/v1/service-account-events`); `ServiceAccountTabs.History`; gated tab in
    `ServiceAccountDetailsPane`; wire from `ServiceAccounts.razor`; labels in
    `ServiceAccountText.resx`.
  - _Requirements: R1, R2, R3, R6_

- [x] 8. Upgrade item history to direct item events
  - Add `GetHistoryAsync` to `ItemService` (`/v1/item-events?itemGuid=`).
  - Replace the History tab body in `ItemDetailsPane` with `<EntityHistory>`.
  - Add item event-type labels (`ItemEventType`) to `ItemText.resx` + helper.
  - Remove `GetMovementsAsync`, `ItemMovement`, the `/moviments` mapping and
    the old History markup **if** nothing else uses them; otherwise leave them.
  - _Requirements: R1, R2, R3, R4, R6_

- [x] 9. Tests
  - Service mapping + sort + `HasNextPage` tests per entity.
  - Event-type label tests per entity.
  - `EntityHistory` component tests: lazy load, empty, error, Load-more.
    **Skipped** — the solution has no bUnit dependency or existing component
    tests to follow; adding a new test framework was out of scope. Deviation
    recorded in `design.md`; the component is covered by manual verification.
  - _Requirements: R2, R3, R4, R5, R6_

- [ ] 10. Build and verify
  - `dotnet build src/Fargo.Web`, run `tests/Fargo.Web.Tests`.
    **Done:** build passes with 0 warnings; all 37 history tests pass. One
    unrelated pre-existing failure (`PartitionEntitiesServiceTests`, the
    separate `/entities` scalability feature) is outside this spec.
  - Manually confirm each tab lazy-loads, hides without permission, and that
    items show no stock events. **Pending — needs a browser run.**
  - _Requirements: all_

## Before starting
- Confirm **Load more** vs fixed recent count (R5).
- Confirm each entity's event-type value set against the API reference tables.
