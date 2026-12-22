# Plan: partition access becomes grant-only (no deny)

## Goal

A partition access record may only **grant** access (`Read` or `ReadAndWrite`).
It can no longer be an explicit **deny**. Permissions keep their deny; this change
is limited to partition access.

## What "deny" does today (so we know what we remove)

Partition access resolves down the hierarchy: access to a partition reaches its
descendants. A **deny** record (`IsDenied = true`) on an actor or a user group is
the only way to carve an exception out of inherited access — it overrides a grant
the target would otherwise inherit from an ancestor partition or from a group
(`ActorAuthorizationResolver`: the nearest record on the path to the root wins,
and among groups a deny beats a grant).

Model today (`PartitionAccessType` = `Read | ReadAndWrite`, plus a separate
`IsDenied` bool):
- `ActorPartitionAccess.IsDenied`, `UserGroupPartitionAccess.IsDenied`
- resolver record `PartitionAccessRecord.IsDenied`
- DB columns `actor_partition_accesses.is_denied`, `user_group_partition_accesses.is_denied`
  (added by migration `20261221143935_AddPartitionAccessTypeAndDeny`)
- contract: `PartitionAccessChange.Deny`, `PartitionAccessRuleDto.Deny`
- surfaced in CLI, MCP, Web.

### Consequence to accept (product decision)

Without deny, partition access is purely **additive**: the only lever to withhold
access on a descendant is to not grant it higher up. You can no longer grant broad
access at an ancestor and subtract a sub-partition. An actor's own record can only
equal or widen what its groups grant, never reduce it. (Note: deny on a **service
account** was already effectively a no-op, since a service account has no groups to
override.) Confirm this is intended before implementing.

## Two ways to do it

### Option A — Reject deny at the write boundary (minimal, reversible)
Keep the column, field and resolver branch, but reject any request with
`Deny = true` in the application layer, and drop the deny affordances from CLI/MCP/Web.
- Pros: small, no migration, no client regeneration, old data still readable.
- Cons: leaves a dead concept in the model and contract; a future reader still sees
  `Deny`/`IsDenied` and has to learn it is inert.

### Option B — Remove deny from partition access end to end (recommended)
Delete the field, columns, resolver branch and the `Deny` contract property; migrate
the data; regenerate the client; update every caller and test.
- Pros: the model tells the truth; no dormant switch.
- Cons: larger; a migration and a Kiota client regeneration; touches more files.

**Recommendation: Option B.** The rule is a permanent product decision, so the model
should not keep a deny it never honors. The steps below are for Option B; Option A is
the subset marked *(A also)*.

## Preconditions / decisions to confirm

1. The additive-only consequence above is intended.
2. Data migration for any existing `is_denied = true` partition rows: **drop them**
   (a deny grants nothing, so dropping it is the faithful translation — the target
   simply falls back to what it inherits). Confirm before writing the migration; this
   can widen effective access for anyone who had a deny.
3. Permissions deny is untouched (`actor_permissions.is_denied`,
   `user_group_permissions.is_denied`, the resolver's permission branch, the
   permission tree editor's Denied column all stay).

## Changes by layer

### 1. Core domain (`Fargo.Core`)
- `Entities/Actors/ActorPartitionAccess.cs`: remove `IsDenied`, the `isDenied` ctor
  params, and the param from `Set`.
- `Entities/UserGroups/UserGroupPartitionAccess.cs`: same removals.
- `Entities/Actors/Actor.cs`: `AddPartitionAccess` (both overloads) drop the
  `isDenied` parameter; update the two call sites and `RemovePartitionAccess` is
  unaffected.
- `Entities/UserGroups/UserGroup.cs`: same for its `AddPartitionAccess` overloads.
- `Entities/Actors/ActorAuthorizationResolver.cs`:
  - `PartitionAccessRecord` loses `IsDenied`.
  - In `Resolve`, delete the partition `groupDenied` set and the `Denied` handling in
    `Direct`/`Effective`; a partition record now always grants. **Keep** the permission
    deny logic (`ResolvePermissions`) exactly as is.
  - Update the `<remarks>` to drop the "a deny on a partition overrides…" rule.

### 2. Persistence (`Fargo.Infrastructure`)
- `Persistence/Configurations/ActorPartitionAccessConfiguration.cs` and
  `UserGroupPartitionAccessConfiguration.cs`: remove the `is_denied` property mapping.
- `Persistence/Repositories/UserResolvedAuthorizationQueryRepository.cs` and
  `Authorization/ActorAuthorizationLoader.cs`: stop reading/projecting `IsDenied` for
  partition accesses (keep it for permissions).
- New migration (e.g. `RemovePartitionAccessDeny`):
  - `Up`: optional data step per decision #2 (delete rows where `is_denied = true`),
    then `DropColumn is_denied` on `actor_partition_accesses` and
    `user_group_partition_accesses`. Do **not** touch the permission tables.
  - `Down`: re-add the columns with `defaultValue: false`.
  - Regenerate `FargoDbContextModelSnapshot.cs` via `dotnet ef`. Never hand-edit
    migration or snapshot files.

### 3. Application contract (`Fargo.Application`)
- `Dtos/ScopeChangeDtos.cs`: remove `PartitionAccessChange.Deny`; update the summary.
  *(A also: keep the property but reject it — see step 7.)*
- `Dtos/Users/UserResolvedAuthorizationDto.cs`, `Dtos/UserGroups/UserGroupDto.cs`,
  `Dtos/ServiceAccounts/ServiceAccountDto.cs`, `Dtos/AuthorizationRuleDtos.cs`:
  drop the partition-access `Deny`/`IsDenied` fields from the read models.
- `Common/Actors/ActorScopeChangeExtensions.cs`: `PartitionsChangePlan.ApplyAsync`
  — `setAccess` drops its `bool` deny argument; the `access.Deny` read goes away.
- Command handlers that call `setAccess` (`Commands/Users/UserSetPartitionsCommand.cs`,
  `Commands/UserGroups/UserGroupSetPartitionsCommand.cs`,
  `Commands/ServiceAccounts/ServiceAccountSetPartitionsCommand.cs`) and the create
  commands: update to the new `AddPartitionAccess` signature.

### 4. REST API (`Fargo.RestApi`)
- No endpoint shape change beyond the DTOs above. Rebuild so
  `Fargo.RestApi/Fargo.RestApi.json` (the OpenAPI the client is generated from) no
  longer contains the partition `deny` fields.

### 5. Client (`Fargo.Client`) — generated, do not hand-edit
- Regenerate with Kiota from the updated `Fargo.RestApi.json`
  (`kiota-lock.json` → `descriptionLocation`, kiota 1.36.1). This removes `Deny` from
  `PartitionAccessChange` and `PartitionAccessRuleDto` and refreshes `kiota-lock.json`.

### 6. Callers of the client
- **CLI** (`Fargo.Cli`): `Commands/PartitionAccessOptions.cs` — drop the `deny` list
  and the deny loop. Remove the `--deny*` option(s) from
  `Commands/Users/SetUserPartitionsCommand.cs`,
  `Commands/UserGroups/SetUserGroupPartitionsCommand.cs`,
  `Commands/ServiceAccounts/SetServiceAccountPartitionsCommand.cs`. Update the GET
  commands that print a deny column.
- **MCP** (`Fargo.Mcp`): `Tools/ToolInput.cs` `ToAccessChanges` drops the `deny`
  parameter and loop; remove the `partitionsToDenyAccess` parameter and its
  `[Description]` from `Tools/UserTools.cs`, `UserGroupTools.cs`,
  `ServiceAccountTools.cs`. Leave the permission deny tools alone.
- **Web** (`Fargo.Web`):
  - `Components/Shared/UserPartitionAccessEditor.razor`: remove the **Denied** button;
    the row offers Undefined / Read / Read&Write only.
  - `Users/UserEditModels.cs`: `PartitionAccessEditState` loses its deny meaning;
    `UserChangesBuilder.Partitions` stops emitting `Deny` (an Undefined state already
    maps to "remove record").
  - `Users/UserService.cs`, `ServiceAccounts/ServiceAccountService.cs`,
    `Common/ActorAccess.cs`, `Components/Shared/ResolvedPartitionAccessList.razor`:
    drop deny from the view models and the read-only display.
  - Resource strings: a partition `State_Denied` label may become unused; remove the
    partition usage but keep the key if the permission editor still uses it.

### 7. Option A only (if chosen instead of B)
- Add a validation in `PartitionsChangePlan.From` (or the command handlers) that
  throws a `FargoApplicationException` with a new `FargoErrorCodes` value
  (e.g. `PartitionAccessDenyNotSupported`, `FargoErrorType.InvalidOperation`) when any
  `PartitionAccessChange.Deny == true`. Add its `ApiError_` entry (web `ApiErrorText`).
- Do the CLI/MCP/Web affordance removals (step 6). Skip steps 1, 2, and the migration.

## Tests to update/add
- `Fargo.Core.Tests`: resolver tests that assert partition deny-wins behavior — remove
  or repurpose; add a test that a descendant inherits a grant with no way to deny.
- `Fargo.Application.Tests/Users/UserSetPartitionsCommandHandlerTests.cs` and the
  user-group / service-account equivalents: drop deny cases; for Option A add a
  "deny rejected" test.
- `Fargo.Infrastructure.Tests/Authorization/UserResolvedAuthorizationQueryRepositoryTests.cs`:
  adjust projection expectations.
- `Fargo.Web.Tests/EntityChangesBuilderTests.cs`: partition change builder no longer
  emits deny.
- CLI/MCP tests referencing the deny option/parameter.

## Rollout order
1. Confirm the three preconditions.
2. Core + resolver, with Core tests green.
3. Persistence + migration (Option B); verify against a scratch database.
4. Application DTOs + handlers; Application tests green.
5. Build RestApi, regenerate OpenAPI JSON, regenerate the Kiota client.
6. CLI, MCP, Web; their tests green.
7. Full solution build and test; manual check of the Web partition editor in light and
   dark mode.

## Verification
- `dotnet build` and `dotnet test` across the solution.
- No `Deny`/`is_denied` left for partition access (permissions excluded):
  `Select-String -Path src,tests -Pattern 'is_denied|\.Deny\b|IsDenied' -Include *.cs,*.razor`
  returns only permission-related and generated hits.
- Web: the partition editor shows Undefined / Read / Read&Write and nothing else;
  saving a previously-denied partition now clears to inherited access.
