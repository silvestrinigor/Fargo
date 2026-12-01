# 27 Container area capacity

Original: `article_container_area_capacity.txt`. Verdict: valid, but "area" is undefined; define it first.

## Current state

`ArticleContainer` has `MaxMass` only. `ArticleDimension` has axes X, Y, Z. `Article.Volume` is derived from the three
axes. There is no area concept. The task references plan 25 for usage.

## Definition (needs confirmation)

Recommended: **footprint area** of an article is `X * Y` (its base). A container's area capacity is the sum of the
footprints of its direct contents, compared with `MaxArea` as a floor-space limit. This ignores stacking, which is
simple and predictable. It does not mean packing efficiency or surface area.
If you meant volume or stacking, change this plan before implementation; volume already exists as a derived value.

## Plan

1. Core: `ArticleContainer.MaxArea` as `AreaQuantity? (value, AreaUnit)`. Add enum `AreaUnit { SquareMillimeter,
   SquareCentimeter, SquareMeter, SquareInch, SquareFoot }` with lookup table `unit_area_types` (same convention as
   plan 22). `SetMaxArea` rejects <= 0.
   `Article.Footprint` => `Dimension.X * Dimension.Y` as `Area?` (null when X or Y missing).
2. Persistence: `max_area_value`, `max_area_unit`, plus generated `max_area_mm2`. Migration.
3. Application: add `maxArea` to the article container create/update DTOs and the article DTO.
4. Enforcement: in the same place as plan 24: reject placement that makes the direct-children footprint exceed
   `MaxArea`. Items with no X/Y are unknown, flagged like unknown mass.
5. Metrics: add `DirectContainedArea` and `HasChildrenWithoutKnownArea` to `item_container_metrics` (plan 25), usage
   endpoint gains an `area` block shaped like `mass`. Capacity band events (plan 26) can later use the larger of the
   two utilizations; do not do it now.
6. Clients, docs, tests (unit, handler, enforcement, migration).

## Depends on

Plans 22, 24, 25. Last of the capacity work.
