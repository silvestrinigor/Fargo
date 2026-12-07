# 19 Audit log retention

Original: `audit_logs_retention_period.txt`. Verdict: valid. Small once plan 18 exists.

## Current state

Audit logs are never purged except by actor cascade. Index `audit_logs(occurred_at)` exists
(`AuditLogConfiguration`), so a range delete is cheap.

## Plan

1. Settings (plan 18): add key `AuditLogRetention` (`TimeSpan?`, general only, no scope). Same floor and
   data-loss acknowledgement rules. Off by default.
2. Maintenance: `AuditLogRetentionService` (or extend the event retention service with a second job; recommended a
   separate service so intervals and failures are independent). Command `PurgeExpiredAuditLogsCommand :
   INonAuditedCommand`; batched `ExecuteDelete where occurred_at < cutoff`. Options `Maintenance:AuditLogRetention`.
3. The purge must not write audit logs for itself (`INonAuditedCommand`). The retention **change** is audited
   (`SettingSetCommand`), and that audit entry is subject to the same retention later.
4. API: reuse `PUT /settings/AuditLogRetention`; add the key to the catalog (`SettingKey`).
5. Docs: `docs/concepts/audit-logs.md` (no longer "never deleted"), `docs/server/operations.md`.
6. CLI/MCP: covered by `fargo settings`.

## Tests

Purge removes only logs older than the cutoff; disabled when null; setting change is audited; batch loop terminates.

## Depends on

Plan 18 (settings), plans 06 and 08 (docs and audit types).

## Outcome

Done. `PurgeExpiredAuditLogsCommand` and `AuditLogRetentionService` (options `Maintenance:AuditLogRetention`), with
the same job lock pattern as event retention.
