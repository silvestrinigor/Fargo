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

## Outcome

Done with the recommended definition: the **footprint** of an article is its first two dimensions multiplied, and a container's area is the sum of the footprints of its **direct** contents. Differences from the plan:

- **Names.** `AreaUnitType` with `unit_area_types` and the abbreviations `mm2`, `cm2`, `m2`, `in2` and `ft2`. `article_containers` has `max_area_value`, `max_area_unit` and the generated `max_area_in_square_millimeters`. `Article.Footprint` is `Dimension.X * Dimension.Y`. The API has `AreaJsonConverter` and `GET /v1/metadata/area-units`.
- **Opt-in enforcement.** Like the maximum mass (plan 24), `enforceMaxArea` is a request flag on the same four requests (CLI `--enforce-max-area`, MCP `enforceMaxArea`). It takes the same capacity lock. `ItemService.ValidateAreaCapacityAsync` checks the direct contents; a moved container counts as its own footprint and event-tracked stock as quantity times footprint.
- **Metrics.** `item_container_metrics` has `direct_contained_area_in_square_millimeters` and `unknown_area_count` (a count, as for the mass). A trigger on `article_dimensions` marks the containers that hold an article when its footprint changes. The migration marks every container so the figures are calculated.
- **Usage.** `GET /v1/items/{guid}/usage` gains an `area` block shaped like `mass` and `containsItemsWithoutArea`. `ContainerContents` carries the direct area of the container itself.
- **Container creation only.** The container constraints are set when the article is created (`maxArea` in the container body, CLI `--container-max-area`, MCP `containerMaxArea`), like the maximum mass; no command changes them later.
- **Events.** Capacity band events stay on the mass, as the plan says.
