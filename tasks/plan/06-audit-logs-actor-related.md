# 06 Audit logs belong to the actor

Original: `audit_logs_are_actor_related.txt`. Verdict: the code already follows the rule; the docs and clients do not.

## Current state

- `AuditLogConfiguration`: FK `ActorGuid -> Actor`, `OnDelete Cascade`. Deleting an actor deletes its audit logs.
- `AuditLog` XML doc says the same, and `AuditLogAccessScope` limits reads to actors the caller can access.
- `docs/concepts/audit-logs.md` still says logs inherit the partition scope of the audited entity and that audit
  logs are never deleted. Both are wrong. Check `docs/server/security.md`, `docs/cli/reference/audit.md`, the
  OpenAPI descriptions in `AuditLogEndpointRouteBuilderExtension` and the MCP audit tool description too.
- Open question: what does "access to the actor" mean? Read `AuditLogAccessScope` and `AuditLogRepository`: an
  actor can read its own logs and those of actors in partitions it can access (or all, with global access).

## Plan

1. Rewrite `docs/concepts/audit-logs.md`: actor-based visibility, cascade delete, retention (plan 19 link), the
   consequence that deleting a user or service account removes its trail.
2. Update endpoint descriptions, CLI help, MCP descriptions, regenerate client.
3. Verify with tests (add if missing):
   - Deleting a user deletes its audit logs (integration test with the real model or `FargoDbContext` on Postgres).
   - A user without access to actor X cannot list or fetch X's logs (`AuditLogSingleQuery` returns not found, not forbidden).
   - Authentication commands (login/logout) of a deleted actor are gone too.
4. Consider the side effect: deleting an actor also removes the audit record of the delete command itself
   (`UserDeleteCommand` is logged under the *caller*, so it survives; deleting yourself does not). Document it.

## Finding

`ReadAuditLogs` is never checked: `AuditLogsQueryHandler` and `AuditLogSingleQueryHandler` only apply the actor scope. The docs now say so.
Enforcing it is a separate decision (see plan 04).

## Depends on

Nothing. Do it together with plan 07.
