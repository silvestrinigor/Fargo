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
