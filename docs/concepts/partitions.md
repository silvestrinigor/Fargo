# Partitions

A **partition** is a node in a hierarchy that scopes data. Every article, item,
and audit log belongs to one or more partitions, and users, user groups, and
service accounts are granted *access* to partitions (and, like users, service
accounts also belong to partitions as members). Partitions are how Fargo answers
the question **"which data may this actor see and act on?"**

Think of partitions as the organizational boundaries of your data — regions,
branches, departments, teams — arranged as a tree.

## The hierarchy

Partitions form a tree with a single **global partition** at the root. The
global partition is special: it has no parent and always exists. Every other
partition has exactly one parent, so the partitions form branches beneath the
global root.

```mermaid
flowchart TD
    Global["Global partition (root)"]
    A["Warehouse A"]
    B["Warehouse B"]
    A1["A · Receiving"]
    A2["A · Shipping"]

    Global --> A
    Global --> B
    A --> A1
    A --> A2
```

Local rules the system always enforces:

- The global partition cannot have a parent.
- A partition cannot be its own parent.
- A partition cannot be moved under one of its own descendants (no cycles).

## Access inheritance

This is the rule that governs everything:

> **Access flows from parent to child, never from child to parent.**

If an actor has access to a partition, they can also access everything in that
partition's **descendants**. Access to a child does **not** grant access to its
parent or to sibling branches.

### Worked example

Using the tree above, suppose:

- **Alice** has access to **Warehouse A**.
- **Bob** has access to **A · Shipping** only.

Then:

| Partition | Alice can access? | Bob can access? |
| --- | --- | --- |
| Global | No | No |
| Warehouse A | Yes | No |
| A · Receiving | Yes (descendant of A) | No |
| A · Shipping | Yes (descendant of A) | Yes |
| Warehouse B | No | No |

Alice sees all of Warehouse A and everything under it. Bob is confined to
Shipping — he cannot step "up" to Warehouse A, nor "sideways" to Receiving.

Access to the **global partition** sits above everything and is therefore
reserved for highly privileged users (such as the built-in administrator).

## How a resource's access is decided

Every partitioned resource (an article, item, or audit log) carries the set of
partitions it belongs to. An actor may access the resource when **any** of the resource's partitions is one the actor can access.

Because access is inherited downward, "a partition the actor can access"
includes any partition that is a descendant of one the actor was granted.

## Read and write access

A partition access has a **type**:

- **Read** lets the actor see the entities in the partition.
- **Read and write** also lets the actor change them.

Reading an entity needs read (or read and write) access to one of its
partitions; editing or deleting it needs **read and write** access to one of
them. An actor with only read access to a partition can see its entities but not
change them. When an actor holds read access to one of an entity's partitions
and read and write to another, the read and write access wins and the actor can
change the entity.

## Granting and denying access

An access can be **granted** or **explicitly denied**, both directly on the
actor and, for a user, through its user groups. The effective access to a
partition is decided by the nearest record on the path from that partition up to
the root, with the actor's own record taking precedence over its groups':

- An explicit record on the actor itself wins over anything its groups say.
- When the actor has none, its groups decide, and among groups a deny wins over
  a grant.
- A deny on a partition overrides access the actor would otherwise inherit from
  an ancestor partition.

So a user who inherits access to Warehouse A from a group, but is explicitly
denied A · Shipping, sees all of Warehouse A except Shipping; and a user denied a
partition on a group but granted it directly keeps the access.

The resolved-authorization view lists every partition visible to the caller as
granted, denied or undefined. It separates the user's direct rule from the
effective access, names contributing groups, reports Read versus ReadAndWrite,
and says when the result comes from an ancestor partition.

## Partitions of a new entity

Every entity is created in the **global partition**, and that membership cannot be removed.

When a create request names partitions, those are added (the actor needs access to each). When it names none, the
entity is also added to every partition **granted to the actor itself**, for a user including the partitions granted
to its user groups. Access reached only by inheritance down the tree does not count. So an actor granted only the global
partition creates entities in the global partition alone, and an actor granted partition `Y` creates them in `Y` and in
the global partition.

An actor with no partition granted cannot create an entity without naming a partition: the request fails with `403`.

An entity may belong to at most **100 partitions**, counting the global partition. A change that would place it in
more is refused; this is a fixed limit that protects performance, not a setting.

The system holds at most **1000 partitions** in total, counting the global partition. Creating one past that limit is
refused; this too is a fixed limit, not a setting.
## Why this matters beyond reads

Partitions are enforced on both reads and writes:

- **Listings and lookups** never return entities outside the actor's accessible
  partitions — the filter is applied when data is fetched.
- **Create, update, and delete** operations check partition access to the
  affected entity (and to any partitions being added) before proceeding; update
  and delete need read and write access, not read alone.

So a user scoped to one branch can neither view nor modify data in another.

## Relationship to permissions

Partitions and [permissions](permissions.md) are independent and **both**
required:

- A permission like "delete items" means nothing on its own — the actor must
  also have partition access to the specific item being deleted.
- Conversely, partition access to a branch does not let an actor perform actions
  they lack the permission for.

See [Users and User Groups](users-and-groups.md) for how an actor accumulates
partition access from direct grants and group membership.
