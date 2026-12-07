# 17 User, user group, service account and partition events

Originals: `user_events.txt`, `user_group_events.txt`, `service_account_events.txt`, `partition_events.txt`.
Verdict: valid. Same pattern as plan 16; implement one entity per pull request.

## Common rules (from plan 16)

Derived table per entity, cascade FK to the owning row, no `Deleted` event, append-only, actor guid, `Sort` and filters,
permission + access scoping, Kiota/CLI/MCP/docs, outbox mapping in plan 20.

## Per entity

| Entity | Table / path | Event types | Owning FK | Read permission | Access scope |
|--------|--------------|-------------|-----------|-----------------|--------------|
| User | `user_events`, `/user-events` | Created, Edited, Activated, Deactivated, PermissionsChanged, UserGroupsChanged, PartitionsChanged, PasswordReset, PasswordExpirationChanged | `actors.guid` cascade | `ReadUserEvents` | caller can read the user (partition access) |
| User group | `user_group_events`, `/user-group-events` | Created, Edited, Activated, Deactivated, PermissionsChanged, PartitionsChanged, ParentChanged | `user_groups.guid` cascade | `ReadUserGroupEvents` | caller can read the group |
| Service account | `service_account_events`, `/service-account-events` | Created, Edited, Activated, Deactivated, PermissionsChanged, PartitionsChanged, SecretRotated | `actors.guid` cascade | `ReadServiceAccountEvents` | caller can read the service account |
| Partition | `partition_events`, `/partition-events` | Created, Edited, ParentChanged | `partitions.guid` cascade | `ReadPartitionEvents` | partition access (per task: the actor needs access to that partition) |

## Notes specific to this code

- **Users and service accounts are both `Actor` rows** (`Actor.cs`, TPT). Two event tables with an FK to `actors.guid`
  is fine, but make sure a user event cannot reference a service account guid. Use a check in the factory
  (`actor.ActorType`) and a test.
- **Audit log vs event overlap.** `UserSetPermissionsCommand` already writes an audit log (removed with the actor) and
  now also an event (kept until the actor is deleted too, since the FK cascades). The difference is that events are the
  entity's public history, queryable per entity and by anyone with access, while audit logs are per actor. State this in
  `docs/concepts/events.md`.
- **Secrets.** Never store passwords, secret values or hashes in `Details`. Rotation events carry no value.
- **Partition deletion.** The task says events are lost with the partition. Partitions form a tree and an access
  boundary; deleting one already cascades through links. Confirm the cascade from `partitions` does not conflict with
  `ItemPartition`/`ArticlePartition` restrictions.
- **Realtime access refresh** (`RealtimeAccessRefreshService`) already depends on permission/partition changes; check it
  does not break when events are recorded in the same transaction.
- The built-in administrator and the global partition cannot be deleted, so their events live forever; document it.

## Steps (repeat per entity)

1. Event class and enum, factory validation.
2. Record in the matching command handlers (`User*Command`, `UserGroup*Command`, ...). One event per command.
3. Configuration, migration, repository, query, DTO, endpoint, permission, catalog.
4. Clients and docs.
5. Tests as in plan 16.

Order: partition, user group, user, service account (smallest to largest surface).

## Depends on

Plan 16.

## Outcome

Done. Tables `user_events`, `user_group_events`, `service_account_events` and `partition_events`, each deleted with
its owner (a trigger removes the `events` base row). Read permissions `ReadUserEvents = 53`, `ReadUserGroupEvents = 54`,
`ReadServiceAccountEvents = 55`, `ReadPartitionEvents = 56`. Endpoints `/user-events`, `/user-group-events`,
`/service-account-events` and `/partition-events`; CLI `fargo <group> events`; MCP `fargo_<entity>_events_list`.
