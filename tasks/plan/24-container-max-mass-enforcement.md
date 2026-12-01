# 24 Enforce `ArticleContainer.MaxMass`

New plan, not in `tasks/*.txt`. Source: `FEATURE-GAPS.md` quick win (GAP-08), confirmed in the code. Plans 25 and 26
report usage against a maximum that nothing enforces today. Without this, a container can report 140% used.

## Current state

- `ArticleContainer.MaxMass` is set through `SetMaxMass` and returned in DTOs. Neither `Item.PlaceInsideContainer` nor
  `ItemService.ValidateAllowedInContainerAsync` nor the event movement path checks it.
- `ItemService` has the repository access to count children, so it is the right place (`Item` cannot see the hierarchy).

## Decision to make first

Strict enforcement needs the total mass of a container's contents, including nested containers and event-tracked
stock. That is the same calculation as plan 25. Two options:

1. **Direct-children check only** (cheap, ships now): sum the mass of the *direct* children plus the new item, using
   `Article.Mass`. Items with unknown mass count as 0 and set a warning flag. No recursion.
2. **Full check** after plan 25's cached `ContainerMetrics` exists: use the stored contained mass.

Recommended: do option 1 now so the rule exists, and switch the check to read `ContainerMetrics` in plan 25.
State plainly in the docs that nested content is included from then on.

## Plan (option 1)

1. `IItemRepository.GetDirectChildrenMassAsync(containerGuid)` returning grams (after plan 22, use `mass_in_grams`).
   Before plan 22, do the sum in memory with UnitsNet over `Article.Mass`.
2. `ItemService.ValidateContainerMassCapacityAsync(parent, member, ct)`; call it where
   `ValidateAllowedInContainerAsync` is called (create item in container, `ItemSetLocationCommand`, supply order
   receive for entity items) and for event movement/creation into a container (`ItemEventCreateCommand`; mass =
   `quantity * article.Mass`).
3. The member's own mass counts, and for a container member its contents count too (nested): when moving a container,
   its recursive contents are heavy. For option 1 include `GetContainedDescendantGuidsAsync` articles' mass of the moved
   subtree. Cost is acceptable on a move.
4. Error: `FargoCoreException(... FargoErrorType.InvalidOperation)` with the container guid, max, projected mass.
5. Concurrency: two parallel inserts can both pass. Use the existing concurrency token on `Item`
   (`IConcurrencyVersioned`) by touching the container row (`context.Entry(container).Property(RowVersion)...`) so
   concurrent inserts into one container conflict and retry. Plan 25's recalculation task fixes drift as well.
6. Docs and CLI help: the rule, unknown-mass behavior.

## Tests

- Rejects when the sum exceeds, accepts when equal, ignores containers without `MaxMass`.
- Unknown mass counts as zero and is flagged.
- Moving a container with heavy content into a small one is rejected.
- Event stock: quantity times unit mass.

## Depends on

Plan 22 (units in grams). Blocks plans 25 and 26.
