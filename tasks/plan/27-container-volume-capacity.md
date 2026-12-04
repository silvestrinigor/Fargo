# 27 Container volume capacity

Original: `article_container_volume_capacity.txt`. The task first read "capacity" as an area and was built that way; it
meant volume, so the area was replaced by the volume.

## Current state

`ArticleContainer` has `MaxMass`. `ArticleDimension` has axes X, Y, Z. `Article.Volume` is derived from the three axes.
The task references plan 25 for usage.

## Definition

The **volume** of an article is `X * Y * Z`. A container's volume capacity is the sum of the volumes of its direct
contents, compared with `MaxVolume`. This ignores stacking and packing efficiency, which is simple and predictable.

## Plan

1. Core: `ArticleContainer.MaxVolume` as `Volume?` (value, `VolumeUnitType`). Enum `VolumeUnitType { CubicMillimeter,
   CubicCentimeter, CubicMeter, CubicInch, CubicFoot }` with lookup table `unit_volume_types` (same convention as
   plan 22). `SetMaxVolume` rejects <= 0.
2. Persistence: `max_volume_value`, `max_volume_unit`, plus generated `max_volume_in_cubic_millimeters`. Migration.
3. Application: add `maxVolume` to the article container create DTO and the article DTO.
4. Enforcement: in the same place as plan 24: reject placement that makes the direct-children volume exceed
   `MaxVolume`. Items with a missing dimension are unknown, flagged like unknown mass.
5. Metrics: add `DirectContainedVolume` and `UnknownVolumeCount` to `item_container_metrics` (plan 25), usage
   endpoint gains a `volume` block shaped like `mass`. Capacity band events (plan 26) can later use the larger of the
   two utilizations; do not do it now.
6. Clients, docs, tests (unit, handler, enforcement, migration).

## Depends on

Plans 22, 24, 25. Last of the capacity work.

## Outcome

Done. The **volume** of an article is its three dimensions multiplied, and a container's volume is the sum of the volumes of its **direct** contents.

- **Names.** `VolumeUnitType` with `unit_volume_types` and the abbreviations `mm3`, `cm3`, `m3`, `in3` and `ft3`. `article_containers` has `max_volume_value`, `max_volume_unit` and the generated `max_volume_in_cubic_millimeters`. The API has `VolumeJsonConverter` and `GET /v1/metadata/volume-units`.
- **Opt-in enforcement.** Like the maximum mass (plan 24), `enforceMaxVolume` is a request flag on the same four requests (CLI `--enforce-max-volume`, MCP `enforceMaxVolume`). It takes the same capacity lock. `ItemService.ValidateVolumeCapacityAsync` checks the direct contents; a moved container counts as its own volume and event-tracked stock as quantity times volume.
- **Metrics.** `item_container_metrics` has `direct_contained_volume_in_cubic_millimeters` and `unknown_volume_count` (a count, as for the mass). A trigger on `article_dimensions` marks the containers that hold an article when its volume changes. The migration marks every container so the figures are calculated.
- **Usage.** `GET /v1/items/{guid}/usage` gains a `volume` block shaped like `mass` and `containsItemsWithoutVolume`. `ContainerContents` carries the direct volume of the container itself.
- **Container creation only.** The container constraints are set when the article is created (`maxVolume` in the container body, CLI `--container-max-volume`, MCP `containerMaxVolume`), like the maximum mass; no command changes them later.
- **Events.** Capacity band events stay on the mass, as the plan says.
- **From the area.** The first version limited the footprint (`X * Y`) as a maximum area. Migration `ContainerVolumeCapacity` renames the columns and clears the stored maximum areas, because an area has no volume equivalent. A container that had one has no maximum volume until the article is created again.