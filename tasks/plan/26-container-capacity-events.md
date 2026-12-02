# 26 Container capacity threshold events

Original: `container_capacity_change_event_and_outbox_message.txt`. Verdict: valid, depends on the metrics from plan 25.

## Task summary

When a container's calculated mass changes, record an event for the container item and an outbox message.
Thresholds: 50% half, 80% high, 90% critical, 100% reached, above 100% exceeded.

## Current state

No container-level events exist. `ItemEvent` records movements of items, not capacity. Entity events are one table per
entity (plan 16), and an item belongs to an article, so the natural owner is the container **item**.

## Design

- Do not emit an event on every mass change. Emit when the container **crosses a threshold** (up or down). Otherwise
  a busy container floods the table. Store the last reported band on the metrics row: `LastReportedBand` (enum
  `CapacityBand { None=0, Half=1, High=2, Critical=3, Reached=4, Exceeded=5 }`, `capacity_bands` lookup).
- Hysteresis: report a downward crossing only when the usage is 2 percentage points below the threshold, to avoid
  flapping around 80%.
- Band computation uses the **total** usage (subtree) from plan 25 and the container's `MaxMass`. Containers without
  `MaxMass` never emit.
- Event table: `container_events` (derived from `Event`, FK to `items.guid` with **cascade**, since the container
  entity is the owner; plan 10 rule), `ContainerEventType.CapacityBandChanged` with `PreviousBand`, `NewBand`,
  `UsedMass`, `MaxMass`, `Unit`. Route `GET /container-events`, permission `ReadContainerEvents`, access = item access.
- Outbox: `container.capacity-changed` through plan 20's envelope with `data = { previousBand, newBand, ... }`.
  Enabled/disabled by the settings of plan 20.
- Actor: the system actor (plan 14) because the change happens in the background service.

## Plan

1. Extend the maintenance service of plan 25: after recalculating a container, compute the band, compare with
   `LastReportedBand`, and in one transaction update the row, add the event and let the interceptor add the outbox
   message.
2. Propagation: when a child container's total changes, the parents' totals change too. After recalculating one
   container, also mark its parent as dirty (the dirty queue already supports it). Bound the depth.
3. Core: `CapacityBand` calculation function (pure, tested). `ContainerEvent` factories.
4. API, CLI, MCP, docs (`docs/concepts/events.md`, `docs/server/integration-events.md`).

## Tests

- Table-driven band calculation (including exactly 50, 80, 90, 100 and above).
- Hysteresis, no duplicate event when the band is unchanged.
- Event and outbox message are in the same transaction.

## Depends on

Plans 14, 20, 25. Plan 16's framework for the event class.

## Outcome

Done, with these differences from the design above:

- **Names.** The only event type is `ContainerEventType.CapacityChanged`, so the integration event is `container.capacity-changed`, as the plan says. The route is `GET /v1/container-events`, the permission `ReadContainerEvents = 59` (granted to the administrators by the migration), the CLI `fargo item container-events` and the MCP tool `fargo_container_events_list`. The `capacity-bands` and `container-event-types` metadata catalogs list the enums.
- **Bands.** `CapacityBands.Of` and `CapacityBands.Next` (Core) hold the thresholds and the 2-point hysteresis. A higher band is reported at once; a lower one only when 2 points below the threshold of the band left, and then it is the band of the utilization.
- **First figure.** A container with no stored figure yet is placed in its band without an event, so the migration (which marks every container) does not flood the history.
- **Where it runs.** `RecalculateContainerMetricsCommand` records the events in the same transaction as the figures. It also checks the containers that hold a changed one (up to 32 levels, only those with a maximum mass) instead of marking the parent, which would recalculate figures that did not change.
- **Reconciliation** marks the containers whose figure it repaired, so their band is checked by the regular recalculation.
- **Band storage.** `item_container_metrics.last_reported_band` (`capacity_bands` lookup). A container whose maximum mass is removed goes back to `None` without an event.
- **Max mass trigger.** A trigger on `article_containers` marks the containers of an article when its maximum mass changes. No command changes a maximum mass today, so it covers direct data changes.
- **Event data.** `previousBand`, `newBand` (names), `usedMass` and `maxMass` (value and unit abbreviation). The used mass is in the unit of the maximum. The outbox message carries the partitions of the container item.
- **Actor.** The system actor.
