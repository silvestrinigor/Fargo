# Fargo.WorkflowTest

An end-to-end **workflow driver** for the Fargo system. It talks to a running
Fargo HTTP API through the real `Fargo.Client` client and runs two scenarios.

## Inventory scenario

1. **Authenticate** as the seeded admin user.
2. **Create container articles + items** (articles of `ArticleType.Container`,
   each with one concrete container item). Each container article is created with
   full detail (colour, mass, the three dimensions, shelf life, external id, unit
   value score and a generous maximum mass); the first one is read back and every
   value asserted to round-trip.
3. **Create product articles**, each with several concrete items. Each product
   article is created entity-tracked with full detail (colour, mass, the three
   dimensions, shelf life, a unique external id and unit value score); the first
   one is read back and every value asserted to round-trip.
4. **Place** every item into a starting container (round-robin).
5. **Relocate** items between containers with a seeded sequence of random moves
   (`PATCH /v1/items/{guid}` with `ParentItemContainerGuid`).
6. **Remove** a subset of items from all containers
   (`RemoveFromParentItemContainer = true`).
7. **Verify** the result against the API: each item's server-side parent
   container, movement-history length, the location chain, and per-container
   occupancy.

## Identity & authorization scenario

Runs after the inventory scenario (toggle with `Workflow:RunIdentityScenarios`).
Every created name is suffixed with a per-run tag so repeated runs against the
same database do not collide. See `IdentityScenario.cs`.

8.  **Partitions** — create a hierarchy (Warehouse > Zone-A, Zone-B), verify the
    parent link, and edit a partition (`PATCH`).
9.  **User groups** — create an `inventory-operators` group with specific
    permissions (`CreateArticle`, `CreateItem`, `EditItem`) and access to Zone-A.
10. **Users** — create an operator (member of the group, inheriting its
    permissions and partition access) and a limited user (Zone-B access, no
    permissions). New users are created password-change-required, so the driver
    clears that via `PUT /v1/identity/password` before logging in as them.
11. **Permission mutation** — grant then revoke a permission on the group
    (`PermissionsToAdd` / `PermissionsToRemove`) and on a user directly, verifying
    each change via `GET`.
12. **Permission enforcement** — log in AS the operator and assert it *can*
    create articles/items in Zone-A but is *denied* (403) creating users, user
    groups, and partitions; log in AS the limited user and assert every write is
    denied.
13. **Partition-access scoping** — the operator can read Zone-A (has access) but
    reading Zone-B returns 404 (outside its access set).
14. **Deletes** — the admin deletes the users, group, and partitions, exercising
    every delete endpoint.

## Inventory calculation scenario

Runs after the identity scenario (toggle with `Workflow:RunInventoryScenarios`).
It builds a known containment layout and asserts every computed inventory number
against the expected value. See `InventoryScenario.cs`.

Layout (all items are of one entity-tracked article):

```
Shelf (container)              <- 2 items directly
  +-- Tote (nested container)  <- 3 items directly
Pallet (container)             <- 1 item directly
```

15. **Article inventory** (`GET /v1/articles/{guid}/inventory`): total = 6;
    Pallet direct = 1; Shelf direct-only (`includeDescendents=false`) = 2; Shelf
    including the nested Tote (`includeDescendents=true`, the default) = 5;
    Shelf + Pallet together = 6.
16. **Container inventory** (`GET /v1/items/{guid}/inventory`): Shelf reports 5
    of the article (recursive — the HTTP endpoint always includes descendants),
    Tote 3, Pallet 1; after emptying the Pallet it reports no row for the article
    (zero-net entries are dropped).
17. **Point-in-time** (`at`): after moving Tote's 3 items to the Pallet, the live
    inventory shows Tote = 0 / Pallet = 4, but as-of a pre-move snapshot Tote = 3
    and the article total = 6 (moves never change the total).
18. **Event-tracked path guard** (`POST /v1/item-events/...`): recording a move
    or an add against an *entity-tracked* article is correctly rejected
    (400 — "not event-tracked"); listing events (requires `ReadItemEvents`)
    succeeds and returns none for that article.

Each assertion is logged individually; the process exits non-zero if any
inventory verification or authorization check fails.

## Article property coverage scenario

Toggle with `Workflow:RunArticlePropertyScenarios`. Creates articles with every
optional property populated and across every article type, reading each back and
asserting the values round-trip. See `ArticlePropertiesScenario.cs`.

19. **Fully-populated Default article**: name, description, shelf life, color,
    mass, all three dimensions (X/Y/Z), a generated external id, and the
    entity tracking mode — every value asserted on read-back.
20. **Typed articles**: a Variation (references its base article), a Pack
    (base article + quantity 12), a Kit (component + quantity), and a Container
    (with a max-mass limit), each verified by type and payload.
21. **Event-tracked article**: created with `TrackingMode = Event` and confirmed
    via the article's `TrackingMode` on read-back (the API capability added for
    this workflow).

## Event-tracked item-events scenario

Toggle with `Workflow:RunStockEventScenarios`. Creates an event-tracked article
and two containers, records add/move/remove stock events, and asserts the
computed event-based inventory. See `StockEventScenario.cs`.

Movement plan (article total on the right):

```
M1 receipt   null -> A   +100   A=100            total=100
M2 transfer  A -> B        40   A=60,  B=40       total=100 (transfer nets 0)
M3 dispatch  B -> null     10   A=60,  B=30       total=90
```

22. **Computed inventory**: article total = 90 (100 received − 10 dispatched),
    Container A net = 60, Container B net = 30 — asserted through both the article
    inventory and the container inventory endpoints.
23. **Lifecycle events do not count**: a Creation (+500) and a Deletion (−20) are
    recorded but leave the computed inventory unchanged (the aggregation reads
    only movement events). The point-in-time inventory before any movement is 0,
    and after the receipt is 100.
24. **Event listing & filters**: the article has 4 stock events total (a move is two: StockMovedTo and StockMovedFrom, sharing a correlation) and 1 of each move type
    events when filtered by `eventType`.

## Stock calculation scenario

Toggle with `Workflow:RunStockCalculationScenario`. Checks stock, mass and volume
through the public client for both tracking modes, and the derived-article
tracking-mode rule. See `StockCalculationScenario.cs`.

25. **Entity-tracked mass and volume**: an article of known mass and dimensions is
    placed in a container; the article inventory count is exact, and the
    container's used mass and volume are present and drop when a unit is removed.
26. **Event-tracked stock and mass**: adding then removing quantities moves the
    net stock (10 then 6) and the container's used mass down with it.
27. **Derived tracking mode**: a variation of an event-tracked article is
    event-tracked, and creating one with a different tracking mode is rejected.
28. **Lost container stock**: in a Shelf holding a nested Box (2 units), one unit
    directly, and one loose unit, the article total is 4, the Shelf-with-descendants
    count is 3 and the Box count is 2. After the Box is marked lost, the two units
    in it drop out: the article total is 2 and the Shelf count is 1, while querying
    the lost Box itself still counts its 2 units (it is the query scope) and an item
    inside it comes back flagged `insideLostContainer` with its own status still
    active. Finding the Box restores every count and clears the flag.

Each assertion is logged individually; the process exits non-zero if any check
fails.

## Multi-container stock-movement scenario

Toggle with `Workflow:RunStockMovementScenario`. Moves event-tracked stock across
three containers (C nested inside B) over a chain of transfers, going beyond the
item-events scenario's two-container single move. See `StockMovementScenario.cs`.

Movement plan (net per container; article total on the right):

```
E1 add    +100 -> A     A=100                  total=100
E2 move 60  A -> B      A=40,  B=60             total=100
E3 move 25  B -> C      A=40,  B=35, C=25       total=100
E4 move 15  A -> C      A=25,  B=35, C=40       total=100
E5 remove 10 from C     A=25,  B=35, C=30       total=90
```

29. **Live net & nested roll-up**: article total = 90; A = 25, B direct = 35,
    C = 30; and because C is nested in B, B with descendants = 65.
30. **Point-in-time** (`at`): the net at each step is reconstructed — 0 before
    any event, A = 100 after the add, A = 40 / B = 60 after the first transfer,
    B direct = 35 / B-with-nested-C = 60 after the second, and the total stays
    100 mid-chain (moves net zero).
31. **Correlation & totals**: each of the three transfers groups its two events
    (`StockMovedTo` + `StockMovedFrom`) under its own correlation, and the
    article has 8 stock events in all (1 add + 3 moves × 2 + 1 remove).

## Service-account lifecycle scenario

Toggle with `Workflow:RunServiceAccountScenario`. Creates a service account,
authenticates as it with its client credentials, and drives its lifecycle. See
`ServiceAccountScenario.cs`.

32. **Create & read-back**: a service account is created with `ReadArticle` and
    access to a zone partition; the client secret is returned once on creation,
    and the read endpoint reflects the client id, active state and permission
    without ever exposing the secret.
33. **Permission gate**: authenticated via `POST /v1/identity/service-token`, the
    account can read an article in its zone but is denied creating one; after the
    admin grants `CreateArticle`, a freshly issued token can create one.
34. **Secret rotation**: rotating the secret returns a new one and invalidates
    the old — a token exchange with the old secret is rejected, the new secret
    succeeds.
35. **Deactivation & delete**: a deactivated account can no longer exchange a
    token, and after deletion it can no longer be read (404).

## User-account lifecycle scenario

Toggle with `Workflow:RunUserAccountLifecycleScenario`. Covers the user-account
lifecycle that the identity scenario does not: dynamic group membership,
password reset/change, password expiration, and activation. See
`UserAccountLifecycleScenario.cs`.

36. **Group membership effect**: a user denied article creation gains it after
    the admin adds it to a group (verified by logging in as the user and through
    `GET /v1/users/{guid}/resolved-authorization`), then loses it again when the
    admin removes it from the group.
37. **Password reset & change**: the admin resets the password (the old one stops
    working), the user changes the reset password to its own, and the changed
    password then logs in.
38. **Password expiration**: the admin sets and then clears the default
    password-expiration period.
39. **Activation gates login**: a deactivated user cannot log in; once
    reactivated it can again.

## Article update scenario

Toggle with `Workflow:RunArticleUpdateScenario`. Edits an article's mutable
detail through `PATCH /v1/articles/{guid}`, complementing the article-property
scenario, which only covers creation. See `ArticleUpdateScenario.cs`.

40. **Edit then clear**: an article is created fully populated, then a PATCH
    changes every mutable value (name, description, colour, mass, all three
    dimensions, shelf life, external id and unit value score) — each change is
    asserted on read-back. A second PATCH clears the optional values with the
    `Remove*` flags (and the per-axis dimension remove flags); each value comes
    back `null`, while the name (which has no remove flag) is left unchanged.

## Container restriction scenario

Toggle with `Workflow:RunContainerRestrictionScenario`. Proves container
restrictions through the item set-location endpoint
(`PUT /v1/items/{guid}/location` with the `enforceMaxMass` / `enforceMaxVolume`
flags). See `ContainerRestrictionScenario.cs`.

41. **Maximum mass**: with a 25 kg container and 10 kg units, placing the first
    two (10, then 20 kg) is allowed; a third (30 kg) is rejected (400) when
    `enforceMaxMass` is set, and the same placement succeeds when it is not —
    the limit is off by default.
42. **Maximum volume**: with a 1.5 m³ container and 1 m³ units, the first unit is
    allowed; a second (2 m³) is rejected (400) when `enforceMaxVolume` is set, and
    allowed through when it is not.
43. **Allowed-articles list**: a container accepts only one article, at most two
    units of it. The first two allowed units go in; a third is rejected (400) for
    exceeding the per-article maximum quantity, and an article that is not on the
    list is rejected (400). The allow-list is always enforced, independent of the
    mass/volume flags.

## Item shelf-life / expiry scenario

Toggle with `Workflow:RunItemExpiryScenario`. Verifies how an item's expiry is
derived from its production date and its article's shelf life. See
`ItemExpiryScenario.cs`.

44. **Expiry from shelf life**: for an article with a 30-day shelf life, an item
    given a production date expires exactly that date plus 30 days; an item
    created with `producedNow` is dated by the server and also expires; an item
    with no production date records none and never expires.
45. **No shelf life, no expiry**: a dated item of an article without a shelf life
    records its production date but has no expiry.
46. **Production-date conflict**: creating an item with both `producedAt` and
    `producedNow` is rejected (400).

This is an internal driver, not a shipped artifact. It is not packaged and has
no independent version.

## Prerequisites

A running Fargo API with a migrated + seeded database. The easiest way is the
Aspire AppHost, which starts PostgreSQL, runs migrations, seeds data and the
API:

```powershell
dotnet run --project src/server/Fargo.AppHost
```

Note the API URL from the Aspire dashboard (or run `Fargo.RestApi`
standalone against your own PostgreSQL and point `Workflow:Server` at it).

## Run

```powershell
# Build once
dotnet build tests/client/Fargo.WorkflowTest

# Run (all settings come from appsettings.json)
dotnet run --project tests/client/Fargo.WorkflowTest
```

The process exits `0` when every verification assertion passes, non-zero
otherwise.

## Configuration

All configuration lives in **`appsettings.json`** under the `Workflow` section —
not in code:

```json
{
  "Workflow": {
    "Server": "http://localhost:5534",
    "Username": "admin",
    "Password": "Senha123@",
    "Containers": 3,
    "Articles": 5,
    "ItemsPerArticle": 4,
    "Moves": 20,
    "Seed": 1234
  }
}
```

| Key               | Meaning                                       |
| ----------------- | --------------------------------------------- |
| `Server`          | API base address                              |
| `Username`        | Login name                                    |
| `Password`        | Login password                                |
| `Containers`      | Number of container items (min 2)             |
| `Articles`        | Number of product articles (min 1)            |
| `ItemsPerArticle` | Items created per product article (min 1)     |
| `Moves`           | Random relocations after placement (>= 0)     |
| `Seed`            | RNG seed (reproducible move sequence)         |
| `NewUserPassword` | Password assigned to users the workflow creates (must satisfy the server policy) |
| `RunTag`          | Suffix appended to generated names; empty = timestamp-based |
| `RunIdentityScenarios` | When `true`, also run the identity/authorization scenario |
| `RunInventoryScenarios` | When `true`, also run the inventory calculation scenario |
| `RunArticlePropertyScenarios` | When `true`, also run the article-property coverage scenario |
| `RunArticleUpdateScenario` | When `true`, also run the article-update (edit/clear) scenario |
| `RunContainerRestrictionScenario` | When `true`, also run the container-restriction scenario |
| `RunItemExpiryScenario` | When `true`, also run the item shelf-life / expiry scenario |
| `RunStockEventScenarios` | When `true`, also run the event-tracked item-events scenario |
| `RunStockMovementScenario` | When `true`, also run the multi-container stock-movement scenario |
| `RunServiceAccountScenario` | When `true`, also run the service-account lifecycle scenario |
| `RunUserAccountLifecycleScenario` | When `true`, also run the user-account lifecycle scenario |

The settings are bound and **validated at startup** (`ValidateOnStart`); a
missing or invalid value fails the run with a clear message.

### Overriding without editing the file

Standard .NET configuration layering applies, in increasing precedence:
`appsettings.json` → `appsettings.{Environment}.json` → environment variables →
command-line arguments. So you can override any value per run:

```powershell
# Environment variable (double underscore = section separator)
$env:Workflow__Moves = 50
dotnet run --project tests/client/Fargo.WorkflowTest

# Command-line argument
dotnet run --project tests/client/Fargo.WorkflowTest -- --Workflow:Server=http://localhost:7563
```

## How it drives the API

The driver uses only the generated `FargoApiClient` surface:

- `client.V1.Identity.Login.PostAsync(IdentityLoginDto)` — authenticate; the
  returned token is stored in the `ITokenStore` so the bearer handler attaches
  it to every later request automatically.
- `client.V1.Articles.PostAsync(ArticleCreateDto)` — create articles
  (`ArticleType` 5 = Container, 1 = Default).
- `client.V1.Items.PostAsync(ItemCreateDto)` — create items.
- `client.V1.Items[guid].PatchAsync(ItemUpdateDto)` — **the move operation**
  (set `ParentItemContainerGuid` to place, `RemoveFromParentItemContainer` to
  take out).
- `client.V1.Items[guid].GetAsync()` / `.Moviments` / `.Location` — verification.
