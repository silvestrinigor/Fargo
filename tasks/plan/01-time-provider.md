# 01 Use `TimeProvider` for every timestamp

Original: `all_date_time_info_using_time_provider.txt`. Verdict: valid.

## Current state

- `TimeProvider` is already used in the application and infrastructure layers (`OutboxSaveChangesInterceptor`,
  maintenance services).
- Core still reads the clock directly: `Event.OccuredAt` (`Events/Event.cs`), `AuditLog.OccurredAt`
  (`Audits/AuditLog.cs`) and two places in `Entities/SupplyOrders/SupplyOrder.cs` (lines ~32 and ~200).
- `Event.OccuredAt` is misspelled.

## Plan

1. Core has no clock. Make the timestamp a constructor or factory parameter.
   - `AuditLog.ForCommand(..., DateTimeOffset occurredAt)`.
   - `Event` gets a `protected Event(DateTimeOffset occurredAt)`; `ItemEvent` factories take `DateTimeOffset occurredAt`
     (required) instead of `DateTimeOffset? occuredAt`. The caller passes the user value or `timeProvider.GetUtcNow()`.
   - `SupplyOrder` methods that stamp placed/received/closed times take the instant as a parameter.
2. Inject `TimeProvider` into the handlers that create these objects: `AuditCommandHandlerDecorator`,
   `ItemCreate/Move/Delete/EventCreate`, `SupplyOrder*` commands. `AddFargoApplication` must register
   `TimeProvider.System` (check it is registered once).
3. Rename `OccuredAt` to `OccurredAt` in Core, DTOs, repository filters. Keep the JSON/DB column names stable only if
   the API contract says so; otherwise treat it as a breaking rename (`!` commit) and regenerate the client.
4. Add an analyzer guard: a test in `Fargo.Core.Tests` that scans the Core assembly for `DateTime(Offset).UtcNow` is
   overkill; use `BannedApiAnalyzers` (`BannedSymbols.txt`) for `System.DateTime.UtcNow`, `DateTimeOffset.UtcNow`,
   `DateTime.Now` in Core and Application.

## Tests

- Replace `DateTimeOffset.UtcNow` in existing tests with `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`).
- Handler tests assert the event/audit time equals the fake clock.

## Depends on

Nothing. Do it first: later plans add new timestamped records and should follow the rule from the start.
