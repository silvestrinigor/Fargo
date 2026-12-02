# 24 Enforce `ArticleContainer.MaxMass`

New plan, not in `tasks/*.txt`. Source: `FEATURE-GAPS.md` quick win (GAP-08), confirmed in the code. Plans 25 and 26
report usage against a maximum that nothing enforces today.

## Current state

- `ArticleContainer.MaxMass` is set through `SetMaxMass` and returned in DTOs. Neither `Item.PlaceInsideContainer` nor
  `ItemService.ValidateAllowedInContainerAsync` nor the event movement path checks it.
- `ItemService` has the repository access to count children, so it is the right place (`Item` cannot see the hierarchy).

## Decision: enforcement is opt-in per request

Decided: `MaxMass` is **not enforced by default**. A request that places stock in a container can ask for the check
with `enforceMaxMass=true`; without it the request succeeds even when the container ends up over its maximum. Over-full
containers are therefore a normal state that plan 25 reports (utilization above 100%), not an error.

Not done for now (can be added later without breaking the API):

- A setting (plan 18 store) that makes enforcement the default. The request parameter would then override it.
- A way to force past an enforced check, and a permission for it. Only needed once enforcement can be the default.

The check itself needs the total mass of a container's contents, the same calculation as plan 25. Do the
direct-children check now and switch it to plan 25's `ContainerMetrics` when that exists:

1. **Now:** sum the mass of the *direct* children plus what is being added, using `Article.Mass`. Items with unknown
   mass count as 0 and are reported. No recursion into the existing contents of the target.
2. **After plan 25:** use the stored contained mass, which includes nested content. State it in the docs then.

## Plan

1. Request parameter `enforceMaxMass` (bool, default false) on every request that puts stock into a container:
   - item create with a parent container and `ItemSetLocationCommand` (body field on the DTOs: `EnforceMaxMass`),
   - item event create, for creation and movement events (body field on `ItemEventCreateDto`),
   - supply order receive (body field on `SupplyOrderReceiveDto`; checked once per receiving container with the sum of
     all lines).
   A body field rather than a query string, so it is part of the command, of the idempotency key and of the audit log.
2. `IItemRepository.GetDirectChildrenMassAsync(containerGuid)` returning grams (after plan 22, use `mass_in_grams`).
   Before plan 22, do the sum in memory with UnitsNet over `Article.Mass`. Event-tracked stock directly in the container
   counts as its net quantity times the unit mass.
3. `ItemService.ValidateContainerMassCapacityAsync(container, addedMass, ct)`, called only when the command asks for it,
   next to `ValidateAllowedInContainerAsync`. The added mass is the member's own mass plus, for a container member, the
   mass of its recursive contents (`GetContainedDescendantGuidsAsync`); for event stock, quantity times unit mass.
4. Error: `FargoApplicationException(..., FargoErrorType.InvalidOperation)` naming the container, the maximum and the
   projected mass, so a client can show it. No check (and no error) when the container has no `MaxMass`.
5. Concurrency, only on the enforced path: two parallel enforced inserts can both pass. Bump the concurrency token of
   the container row (`IConcurrencyVersioned`) so they conflict and one retries. Unenforced requests do not touch the
   container row, so they never contend.
6. CLI: `--enforce-max-mass` on `item create`, `item move`, `item event create|move` and `supply-order receive`. MCP: an
   `enforceMaxMass` argument on the matching tools. Docs: the rule, that it is opt-in, and the unknown-mass behavior.

## Tests

- Without the flag, an over-full placement succeeds and nothing is checked (repository not called).
- With the flag: rejects when the projected sum exceeds, accepts when equal, ignores containers without `MaxMass`.
- Unknown mass counts as zero and is reported.
- Moving a container with heavy content into a small one is rejected when enforced.
- Event stock: quantity times unit mass; supply order receive sums its lines per container.
- The flag is part of the idempotency key: the same key with a different flag is a conflict.

## Depends on

Plan 22 (units in grams) for the SQL sum; the in-memory sum works before it. Blocks plans 25 and 26.

## Outcome

Done, opt-in as decided, with the direct-contents check summed in memory (plan 22 can move it to SQL in grams).

- `EnforceMaxMass` on `ItemCreateDto`, `ItemSetLocationDto`, `ItemEventCreateDto` and `SupplyOrderReceiveDto`.
  CLI `--enforce-max-mass` on `item create`, `item move`, `item event create` and `item event move`; MCP
  `enforceMaxMass` on the matching tools. There is no supply order CLI or MCP command to extend.
- Concurrency: instead of bumping the container's `xmin`, an enforced placement takes a transaction-scoped advisory
  lock on the container's capacity, so a concurrent enforced placement waits instead of failing with a concurrency
  error. Item create became a transactional command for it.
- Unknown masses are reported in the error message only (a successful request has no warning channel).
- Switched to plan 25's stored figures: the check now counts what is inside nested containers too (`GetContentsMassAsync(..., includeDescendants: true)`). The advisory lock stays.
- `ContainerMassPersistenceTests` ran against Postgres with plan 25 and found a broken event stock query (`event.article_guid`), fixed.
