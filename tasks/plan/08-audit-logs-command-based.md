# 08 One audit log type per command

Original: `audit_logs_command_based.txt`. Verdict: valid, with a data-migration caveat.

## Current state

- `AuditLogType` (`Core/Audits/AuditLogType.cs`) is a coarse family (`EntityCreated`, `EntityUpdated`, ...), 16 values.
- `AuditLog.CommandName` is a string holding `typeof(TCommand).Name`.
- `AuditLogTypeResolver` maps command type -> family and throws on an unmapped command. About 50 commands exist.
- The audit enum is exposed at `GET /metadata/audit-log-types` already (`MetadataCatalog.AuditLogTypes`), but as the
  coarse enum, and the table lookup is built by `ApplyEnumLookups`.

## Plan

1. Redefine `AuditLogType` as one member per command, for example `ArticleCreate = 1001`. Do not reuse 1-16: the
   existing rows hold them. Strategy:
   - Keep the old members as `[Obsolete]` for legacy rows (`EntityCreated = 1` ...), add the new members from 100 up.
   - Write a migration that maps `command_name` -> new type for every row, then drops `command_name`.
     Unknown names map to a catch-all `Legacy = 99` so the migration cannot fail.
2. `AuditLogTypeResolver`: change the value to the new member; remove the family notion. Keep the "unmapped command
   throws" test, extend it with "every `ICommand` type maps to a unique `AuditLogType`" (reflection over the
   Application assembly). That guarantees one value per command.
3. Delete `AuditLog.CommandName` and the `ArgumentException.ThrowIfNullOrWhiteSpace(commandName)` check; the decorator
   passes only the type.
4. Naming rule: `<Entity><Action>` matching the command class without the `Command` suffix.
5. Endpoint: `GET /audit-log-types` is requested. The catalog endpoint already exists at `/metadata/audit-log-types`;
   confirm the route (`MetadataEndpointRouteBuilderExtension`) and keep one. Recommended: keep the metadata route,
   do not add a duplicate.
6. Table: `audit_log_types` is created by the enum lookup convention; check the name in `EnumLookupConfiguration`
   (the task asks for `audit_log_types`).
7. Filtering: add an `auditLogType` filter to `AuditLogsQuery` (cheap now that the type is specific).
8. Clients/docs: list of types in `docs/concepts/audit-logs.md` is generated from the catalog, do not hand-write it;
   CLI `fargo metadata audit-log-types`.

## Caveats

- The enum becomes long and must grow with every new command. Fail the build with the reflection test, not at runtime.
- Public enum values are an API contract. Pick the numbering once.

## Depends on

Plans 07 and 09 (single migration). Every later plan that adds a command adds an enum member here.
