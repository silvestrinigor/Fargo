# Plan: maximum number of partitions in the system

## Goal

Cap how many partitions may exist in the whole system, and refuse creating one
past the cap. Proposed value: **1000 partitions**, counting the global partition.
It is a fixed performance/safety guardrail baked into the code, not user-settable
(consistent with the partition-membership cap already shipped).

This is different from the membership cap: that limits how many partitions one
*entity* belongs to; this limits the *total count of partition rows* in the
database.

## What the code looks like today (grounding)

- A partition is created in exactly two places:
  - `PartitionCreateCommandHandler` — the user-facing create
    (`POST /v1/partitions`), which resolves the parent, builds
    `Partition.CreatePartition(...)` and calls `partitionRepository.Add(...)`.
  - `InitializeSystemCommand` — bootstrap, creates the one global partition via
    `Partition.CreateGlobalPartition(...)`. Runs once, when the count is 0.
- `IPartitionRepository` (in `Fargo.Core.Entities.Partitions`) has
  `GetByGuidAsync`, `GetDescendantGuidsAsync`, `HasChildrenAsync`, an advisory
  lock for re-parenting, etc. **No count method yet.** Implementation:
  `Infrastructure/Persistence/Repositories/PartitionRepository.cs`.
- The create handler already throws `FargoApplicationException` with a
  `FargoErrorCodes` code (e.g. `PartitionParentRequired`), so an application-layer
  rule with a coded error is the established pattern here.
- Application errors that report a value are a `FargoApplicationException`
  subclass whose properties the API maps to `parameters` in
  `ApplicationExceptionHandler.ParametersOf` (e.g.
  `SettingDataLossNotAcknowledgedFargoApplicationException` → `days`). The Web app
  mirrors each code in `Resources/ApiErrorText.resx`; `ResourceTests` fails if a
  code has none. Codes are also listed in `docs/web-api/error-codes.md`, kept in
  step by `FargoErrorCodesTests`.

## Enforcement point

The total count is a repository concern, so enforce in the **Application layer**
in `PartitionCreateCommandHandler`, before `partitionRepository.Add(...)`:

```
if (await partitionRepository.CountAsync(cancellationToken) >= SystemLimits.MaxPartitions)
    throw new PartitionLimitReachedFargoApplicationException(SystemLimits.MaxPartitions);
```

- `InitializeSystemCommand` (bootstrap) is a different handler and is not guarded,
  so the global partition is always created; the count is 0 there anyway.
- Place the check after the permission check and before resolving the parent (fail
  fast and cheap), or right before `Add` — either is fine; before `Add` keeps it
  next to the mutation.

### The limit value

A fixed constant in Core, in a new `SystemLimits` class (system-wide capacity
caps), kept separate from `RelationLimits` (per-entity relation caps) because the
two mean different things:

```
// Core/Common/SystemLimits.cs (new)
public static class SystemLimits
{
    /// The most partitions that may exist at once, counting the global partition.
    public const int MaxPartitions = 1000;
}
```

### Concurrency

Two creates racing could both read `count == 999` and both insert, overshooting
by one or two. For a soft performance cap that is acceptable; document it. If a
hard guarantee is ever needed, take the repository's existing global advisory lock
around the count+insert (the same mechanism used for re-parenting) — not worth it
now.

## Error contract

- `FargoErrorCodes`: add `public const string PartitionLimitReached = "Partition.LimitReached";`
  and catalog entry
  `new(PartitionLimitReached, "The maximum number of partitions has been reached.", ["max"])`
  (in the `// Partitions.` section and the `All` list).
- New `Application/Exceptions/Partitions/PartitionLimitReachedFargoApplicationException(int max)`
  : `FargoApplicationException(FargoErrorCodes.PartitionLimitReached, "...", FargoErrorType.InvalidOperation)`,
  exposing `Max` (mirrors `SettingDataLossNotAcknowledgedFargoApplicationException`).
- `ApplicationExceptionHandler.ParametersOf`: add
  `PartitionLimitReachedFargoApplicationException ex => new() { ["max"] = ex.Max }`.
  Falls through to the default case (HTTP 400). No new switch arm needed.
- `docs/web-api/error-codes.md`: add the `Partition.LimitReached` row with `max`.

## Repository

- `IPartitionRepository`: add `Task<int> CountAsync(CancellationToken cancellationToken = default);`
  (count of all partition rows).
- `PartitionRepository`: implement with EF `CountAsync` on the partitions set.
- No migration: counting needs no schema change.

## Web (Fargo.Web)

- `Resources/ApiErrorText.resx`: add `ApiError_Partition_LimitReached` =
  "The maximum number of partitions ({max}) has been reached." (required or
  `ResourceTests` fails; `ApiErrors` fills `{max}`).
- Create flow (`Components/Partitions/PartitionCreatePanel`, opened from
  `CreateMenu` / "New child partition"): the reactive path works unchanged — a
  create at the cap surfaces the API error. Proactive path (optional, phase 2):
  disable the create action / show "N of max" when near the cap, reading the count
  from the existing partition list/tree data.

## CLI / MCP

Error surfaces automatically through the shared client; no change needed.

## Tests

- **Application** (`PartitionCreateCommandHandlerTests`): create is refused with
  `PartitionLimitReached` when `CountAsync` returns `>= MaxPartitions`; succeeds
  when below. (Mock `partitionRepository.CountAsync`.)
- **Core**: `FargoErrorCodesTests` stays green (new code in `All` + doc).
- **RestApi** (optional): the create endpoint maps the error to ProblemDetails
  with the `max` parameter and HTTP 400.
- **Web**: `ResourceTests` passes; `ApiErrors.Message` renders `{max}`.
- **Infrastructure** (optional): `CountAsync` returns the row count.

## Docs

- `docs/concepts/partitions.md`: note the system-wide cap (1000, includes global).

## Touch list

- `src/Fargo.Core/Common/SystemLimits.cs` (new)
- `src/Fargo.Core/Entities/Partitions/IPartitionRepository.cs` (`CountAsync`)
- `src/Fargo.Core/Common/FargoErrorCodes.cs` (code + catalog entry)
- `src/Fargo.Application/Exceptions/Partitions/PartitionLimitReachedFargoApplicationException.cs` (new)
- `src/Fargo.Application/Commands/Partitions/PartitionCreateCommand.cs` (the guard)
- `src/Fargo.Infrastructure/Persistence/Repositories/PartitionRepository.cs` (`CountAsync`)
- `src/Fargo.RestApi/ExceptionHandlers/ApplicationExceptionHandler.cs` (`max` parameter)
- `src/Fargo.Web/Resources/ApiErrorText.resx` (new `ApiError_` entry)
- `docs/web-api/error-codes.md`, `docs/concepts/partitions.md`
- tests in `tests/Fargo.Application.Tests` (and optionally RestApi/Infrastructure/Web)

No database migration, no contract type change, no settings UI.

## Open questions

1. Value **1000**, and does it count the global partition? (plan assumes yes)
2. Fixed, not user-settable, like the membership cap? (plan assumes yes)
3. Soft cap (tiny over-count possible under a race) acceptable, or a hard
   guarantee via the advisory lock? (plan assumes soft)
4. Proactive create-disabled UI now, or just surface the API error first?
