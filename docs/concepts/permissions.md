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
| Items | read, create, delete, edit, mark lost, fix |
| Assembly | assemble and disassemble kits and packs |
| Users | read, create, delete, edit, change another user's password |
| User groups | read, create, delete, edit, change members |
| Partitions | read, create, delete, edit |
| Audit logs | read |
| Item events | read |
| Article, user, user group, service account, partition and item events | read (one permission each) |
| System | read and edit the system settings |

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

A permission can be:

- **granted directly to a user**,
- **granted to a user group** the user belongs to (and inherited through
  [nested groups](users-and-groups.md#nesting-groups)), or
- **explicitly denied**, directly on a user or on a group.

A user's **effective permissions** resolve by these rules:

- An explicit record on the user itself wins over anything its groups say for
  the same permission: a direct grant grants it, a direct deny blocks it.
- When the user has no record of its own, its groups decide. Among groups a
  deny wins over a grant.
- A deny is therefore the way to carve an exception out of a permission a user
  would otherwise inherit from a group.

Clearing a permission removes the explicit record (grant or deny) so any
inherited one applies again. Granting or denying a permission is gated: an actor
can only grant or deny a permission it already holds, which prevents handing out
or blocking access it does not have itself.

The resolved-authorization view for a user reports every permission as granted,
denied or undefined. It shows the direct user record separately from the
effective result and identifies active user groups that contributed. This makes
a group-derived result distinguishable from an explicit rule on the user.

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
