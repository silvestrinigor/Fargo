# Permissions

A **permission** authorizes a specific *kind of action*. Permissions decide what
an actor may *do*; [partitions](partitions.md) decide what data the action may
touch. An operation is allowed only when the actor holds the required permission
**and** has partition access to the affected data.

## The catalog of actions

Each permission corresponds to one action. Most resources have a
create / delete / edit triple, plus a few targeted actions:

| Area | Permissions |
| --- | --- |
| Articles | read, create, delete, edit, activate |
| Items | read, create, delete, edit, mark lost |
| Assembly | assemble and disassemble kits and packs (reading assemblies uses the article item events read permission) |
| Users | read, create, delete, edit, change another user's password |
| User groups | read, create, delete, edit, change members |
| Partitions | read, create, delete, edit |
| Audit logs | read |
| Item events | read |
| Article, user, user group, service account, partition and item events | read (one permission each) |
| Settings | read, edit |

Some actions are deliberately separated from the basic edit permission because
they are more sensitive — for example, changing another user's password or
changing a group's membership are distinct from editing the user or group's
other fields, and reading audit logs is its own permission rather than being
implied by any edit right. Reading item events — the stream of stock changes
recorded for event-tracked articles — is likewise a distinct read permission.

Reading an entity needs its own read permission: read article, read item, read
user, read user group or read partition. It covers getting one entity and listing
them, and for articles and items also their inventory, location and movements. A
user can always read their own profile without read user. The read permissions are
granted to the Administrators group and the admin user when Fargo is initialized,
and the migration that adds them grants them to those two only. Every other user or
group must be granted them explicitly, otherwise reads return `403 Forbidden`.

## Direct and inherited grants

A permission can be granted:

- **directly to a user**, or
- **to a user group** the user belongs to (and is inherited through
  [nested groups](users-and-groups.md#nesting-groups)).

A user's **effective permissions** are the union of all of these. There is no
"deny" — access is additive. Removing a permission means removing every grant
(direct and via groups) that provides it.

## How a permission is enforced

Before changing state, a handler checks the required permission against the
resolved actor. If the actor lacks it, the request is rejected with
**`403 Forbidden`**. For example, creating a partition requires the
"create partition" permission; without it the operation never runs.

Granting a permission is itself gated: an actor can only grant a permission it
already holds. This prevents privilege escalation — you cannot hand out access
you do not have yourself.

## Permission is necessary but not sufficient

Holding a permission is only half of an authorization decision. The actor must
*also* have [partition access](partitions.md) to the specific entity involved.

- A user with "delete items" but no access to Warehouse B cannot delete an item
  in Warehouse B.
- A user with access to Warehouse B but without "delete items" cannot delete
  items there either.

Both checks must pass. See [Users and User Groups](users-and-groups.md#how-a-users-effective-access-is-composed)
for how an actor accumulates both permissions and partition access.
