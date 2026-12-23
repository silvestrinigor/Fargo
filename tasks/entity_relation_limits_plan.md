# Plan: maximum quantity of entity relations (fixed performance guardrail)

## Goal

Cap how many relations of a given kind an entity may hold, and refuse any change
that would exceed the cap. The cap is a **fixed guardrail defined in code**, not
user-configurable — it exists to protect performance (an entity in thousands of
partitions degrades queries and UI), not to be tuned per deployment.

First relation to cap: **partition memberships**. The design is a reusable recipe
so other bounded relations (kit components, container allowed articles, group
memberships, ...) can be capped the same way later.

## Decision history

Considered making it an admin-settable system setting, then decided **not**
user-settable: it is an internal performance invariant, so a code constant is
simpler and avoids a settings entity, migration, endpoints, client regen and UI.

## What the code looks like today (grounding)

- Partition membership is shared by every kind on the base
  `Fargo.Core.Entities.Entity`, stored in the `entity_partitions` table. Every
  add-path goes through `Entity.AddPartition(Partition)` (and the internal
  `AddPartition(Guid)` used for the global partition at creation).
  `AddPartition` is idempotent and calls the per-kind hook `ValidateAddPartition`.
- Set-partitions is one command per kind (`ArticleSetPartitionsCommand`,
  `ItemSetPartitionsCommand`, `UserSetPartitionsCommand`,
  `UserGroupSetPartitionsCommand`, `ServiceAccountSetPartitionsCommand`), all
  building `PartitionsChangePlan.FromMemberships(...)` and calling
  `plan.ApplyMembershipsAsync(... entity.AddPartition, entity.RemovePartition)`.
  Create/assemble commands call `AddPartition` directly.
- `PartitionsChangePlan.ApplyAsync` applies **additions before removals**.
- Capacity limits are already modelled as domain exceptions + an error catalog:
  `FargoErrorCodes` entries `new(code, message, [paramNames])` (e.g.
  `ItemContainerMaxQuantityExceeded` with `["maxQuantity"]`); a
  `FargoCoreException` subclass carries the code + parameter values;
  `RestApi/ExceptionHandlers/CoreExceptionHandler` maps it to ProblemDetails; the
  Web app mirrors every code in `Resources/ApiErrorText.resx` and a
  `ResourceTests` fails if a code has no entry.

## Enforcement point

Enforce in the domain, on the base `Entity`, so every path (create, assemble,
set-partitions, any future caller) is covered by one guard with no value to pass
around.

```
// Core/Common/RelationLimits.cs  (new) — one place for all relation caps
public static class RelationLimits
{
    /// Includes the global partition. Chosen as a performance ceiling, not a
    /// business rule; raising it is a deliberate code change.
    public const int MaxPartitionMemberships = 100;
}

// Entity.cs
protected virtual int MaxPartitionMemberships => RelationLimits.MaxPartitionMemberships;

public void AddPartition(Partition partition)
{
    ArgumentNullException.ThrowIfNull(partition);
    ValidateAddPartition(partition);

    if (partitions.Any(p => p.PartitionGuid == partition.Guid))
        return;                          // idempotent: re-adding at the cap is fine

    if (partitions.Count >= MaxPartitionMemberships)
        throw new EntityPartitionLimitExceededFargoCoreException(MaxPartitionMemberships);

    partitions.Add(new EntityPartition(this, partition));
}
```

Apply the same guard in the internal `AddPartition(Guid)` overload (the global
partition at creation). A kind that ever needs a different ceiling overrides
`MaxPartitionMemberships`.

Because the guard fires only when *adding a new* partition, an entity that is
somehow already at/over the cap (e.g. after the constant is lowered in a future
release) can still be read and have partitions **removed** — only further
additions are blocked. No data migration or backfill is needed.

### Ordering fix (important)

`PartitionsChangePlan.ApplyAsync` adds before removes. An entity already at the
cap that swaps one partition for another in the same request (remove A, add B)
would transiently hit `count == cap` on the add and be refused. Fix: apply
**removals before additions** in `ApplyAsync`. Net effect is unchanged for every
other case; access checks are per-partition and order-independent.

(Alternative considered: a net final-count check after the plan applies.
Rejected because create/assemble don't go through the plan, so the per-add guard
is needed there anyway; one guard + removals-first is simpler than two sites.)

## Error contract

- `FargoErrorCodes`: add
  `public const string EntityPartitionLimitExceeded = "Entity.PartitionLimitExceeded";`
  and catalog entry
  `new(EntityPartitionLimitExceeded, "An entity cannot belong to more than {max} partitions.", ["max"])`.
- New `Core/Exceptions/Entities/EntityPartitionLimitExceededFargoCoreException(int max)`
  : `FargoCoreException(FargoErrorCodes.EntityPartitionLimitExceeded, "...", FargoErrorType.InvalidOperation)`,
  exposing `Max` and supplying the `max` parameter value the same way
  `ItemContainerMaxQuantityExceeded` supplies `maxQuantity` (mirror that class).
- `CoreExceptionHandler` already maps `FargoCoreException` to ProblemDetails, so
  REST/CLI/MCP/Client surface the error automatically — **no contract change,
  no client regeneration, no settings endpoint or UI.**

## Web UI (Fargo.Web)

- `Resources/ApiErrorText.resx`: add `ApiError_Entity_PartitionLimitExceeded` =
  "An entity cannot belong to more than {max} partitions." (required or
  `ResourceTests` fails). `ApiErrors` already fills `{max}` from the problem
  parameters.
- `Components/Shared/PartitionPicker`: the reactive path works unchanged (a save
  beyond the cap shows the API error on the Partitions topic). Proactive path
  (optional, phase 2): show "N of max" and disable "add" at the cap. Since the
  cap is a fixed constant, the Web app can mirror it from a single shared source
  (e.g. a small limits value exposed via the existing metadata endpoint) rather
  than hardcoding a second copy.

## Generalization to other relations (the recipe)

Partitions ship now. For any future bounded relation, repeat: a `RelationLimits`
constant, a count guard at the single domain add-point, a `FargoErrorCodes`
entry + `FargoCoreException` subclass, an `ApiErrorText` entry, and tests.
Candidates already visible: kit components, container allowed-articles, a user's
group memberships. Build a generic framework only when the second case lands
(YAGNI).

## Tests

- **Core** (`Entity`/a concrete kind): adding up to the cap succeeds; the
  (cap+1)-th add throws `EntityPartitionLimitExceeded`; re-adding an existing
  partition while at the cap is a no-op; remove-then-add at the cap succeeds; the
  global partition is counted as documented.
- **Application**: a set-partitions request that removes one and adds one while
  at the cap succeeds (verifies removals-first); a request that adds beyond the
  cap is refused with the right code.
- **RestApi**: the endpoint returns the ProblemDetails code and the `max`
  parameter.
- **Web**: `ResourceTests` passes (new `ApiError_` key) and `ApiErrors.Message`
  renders the `{max}` placeholder.

## Docs

- `docs/concepts/partitions.md`: state the membership cap and that it counts the
  global partition.

## Touch list

- `src/Fargo.Core/Common/RelationLimits.cs` (new)
- `src/Fargo.Core/Entities/Entity.cs` (guard + virtual)
- `src/Fargo.Core/Common/FargoErrorCodes.cs` (code + catalog entry)
- `src/Fargo.Core/Exceptions/Entities/EntityPartitionLimitExceededFargoCoreException.cs` (new)
- `src/Fargo.Application/Common/Actors/ActorScopeChangeExtensions.cs` (`ApplyAsync` removals-first)
- `src/Fargo.Web/Resources/ApiErrorText.resx` (new `ApiError_` entry)
- `docs/concepts/partitions.md`
- tests in `tests/Fargo.Core.Tests`, `tests/Fargo.Application.Tests`,
  `tests/Fargo.RestApi.Tests` (or equivalent), `tests/Fargo.Web.Tests`

No database migration, no contract/client change, no settings UI.

## Open questions

1. The number — 100? (plan's placeholder)
2. Does the mandatory global partition count toward the cap? (plan assumes yes)
3. Same cap for every entity kind (plan assumes yes), or per-kind values?
4. Apply only to partition memberships now, or wire another relation in this pass?
5. Proactive PartitionPicker UI now, or just surface the API error first?
