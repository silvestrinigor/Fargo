# 04 Read permissions per entity

Original: `read_entities_action_types.txt`. Verdict: valid.

## Current state

`ActionType` (`Core/Entities/Actors/ActionType.cs`) has read permissions only for `ReadAuditLogs`, `ReadItemEvents`,
`ReadServiceAccount`, `ReadSupplyOrders`. Reading articles, items, users, user groups and partitions is gated only by
partition access. Values go up to 45; they are stored in role tables, so numbers never change.

Risk: existing users and groups hold no read permission. Adding a hard check locks everyone out of reads.

## Plan

1. Add: `ReadArticle = 46`, `ReadItem = 47`, `ReadUser = 48`, `ReadUserGroup = 49`, `ReadPartition = 50`.
   Check there is no pending value in plan 12-17 first, and renumber this plan, not existing ones.
   (`ReadServiceAccount`, `ReadAuditLogs`, `ReadItemEvents`, `ReadSupplyOrders` already exist.)
2. Migration: grant each new permission to every actor/group that already has any `Create*`/`Edit*`/`Delete*` right on
   the same entity, and to the built-in administrator. Insert into the permission tables and the `action_types`
   lookup table. Decide and document whether plain members keep reading (recommended: grant to all existing users
   and groups once, so behavior does not change on upgrade).
3. Handlers: add `actor.ThrowIfPermissionDenied(ActionType.ReadX)` to every query in `Queries/Articles`, `Items`,
   `Users`, `UserGroups`, `Partitions` (single and list, inventory, location, moviments, barcode lookup).
   Keep the partition filter after the permission check.
4. Internal reads done inside commands (loading an item to move it) must not require the read permission: those
   handlers use repositories directly, not queries. Check that no command calls a query handler.
5. `ActorResolver`/`SecurityPrincipal` for the caller's own profile (`/identity`, `GET /users/{self}`) stays allowed.
   Define that rule in `UserSingleQuery`.
6. Catalog: `Describe<ActionType>()` picks the new values up. Update the CLI permission name parsing and the MCP
   permission descriptions.
7. Docs: `docs/concepts/permissions.md` table, upgrade note.

## Tests

- For each query: denied without the permission, allowed with it, still filtered by partition.
- Migration test: an existing editor keeps read access.

## Depends on

Nothing, but do it before plan 16/17 so the new event queries use the same permission naming.

## Outcome

Done. The values ended up as `ReadArticle = 48`, `ReadItem = 49`, `ReadUser = 50`, `ReadUserGroup = 51` and
`ReadPartition = 52`, because 46 and 47 went to `ActivateArticle` and `ReadArticleEvents` first. A user reads their
own profile without `ReadUser`. Step 2 was narrowed on purpose: the migration
`AddUserGroupServiceAccountPartitionEvents` grants the new action types (46 to 56) only to the Administrators group
and the admin user. Other existing users and groups get nothing and must be granted read permissions by hand.
