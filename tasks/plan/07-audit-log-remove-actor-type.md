# 07 Remove `ActorType` from audit logs

Original: `audit_log_dont_need_save_actor_type.txt`. Verdict: valid. The actor row already holds the type.

## Current state

- `AuditLog.ActorType` is set from `ICurrentActor.ActorType` in `AuditCommandHandlerDecorator`.
- `AuditLogsQuery` filters by `ActorType`, and `AuditLogDto` returns it.
- `Actor` carries `ActorType` (`Core/Entities/Actors/Actor.cs`), and the audit FK to `Actor` exists.
- Raw SQL: search `FargoDbContext`, `AuditLogRepository` and migrations for `actor_type`/`ActorType` strings.

## Plan

1. Core: drop the property and the factory parameter (`AuditLog.ForCommand`).
2. Infrastructure: remove from `AuditLogConfiguration` (if configured), add a migration dropping the column and any
   index that includes it. The type can be read back by joining `actors`.
3. Query: keep the `actorType` filter by joining `Actor` (`context.Set<Actor>().Where(a => a.ActorType == t)`), since
   filtering is useful and the data is still there. In the DTO, keep `ActorGuid` only. Decide whether to keep
   `ActorType` in `AuditLogDto` as a join result; recommended: remove it, to follow the task, and keep the filter.
4. Update `AuditLogDto`, endpoint, Kiota client, CLI output columns, MCP formatting.
5. Docs: `docs/concepts/audit-logs.md`, `docs/cli/reference/audit.md`.
6. Search tests and raw SQL for the column (`grep -rn "ActorType" tests src --include=*.cs` and migration SQL).

## Tests

- Migration applies on a database with rows.
- Filter by `actorType=User` returns only logs of users (service-account logs excluded).
- Repository tests no longer construct `AuditLog` with a type.

## Depends on

Do in the same migration as plans 08 and 09 (one audit-log migration, one client regeneration).
