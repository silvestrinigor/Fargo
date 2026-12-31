# Concepts

This section explains the ideas Fargo is built on, in plain terms, independent
of any API or code. If you want to understand *what the system models and how it
behaves* — what a user is, how permissions and partitions decide who can do and
see what, how items live inside containers, and how audit logs are scoped — start
here.

For implementation detail (types, interfaces, database schema), see the
[Server](~/server/overview.md) section and the
[.NET API Reference](~/api/index.md).

## The mental model

Fargo manages the physical contents of a warehouse or stockroom and controls who
may see and change them. Three ideas carry most of the weight:

1. **What exists** — the catalog of product definitions (**articles**) and the
   physical units of those definitions (**items**).
2. **Who can act** — accounts (**users**) and the groups they belong to
   (**user groups**), each carrying **permissions**.
3. **Who can see what** — a hierarchy of **partitions** that scopes every piece
   of data to a slice of the organization.

Every command that changes the system is written to an **audit log** owned by the
actor that executed it, so the history of the system is attributable.

## How the pieces fit together

```mermaid
flowchart TD
    subgraph Catalog
        Article["Article<br/>(definition)"]
        Item["Item<br/>(physical unit)"]
        Item -->|instance of| Article
        Item -->|contained in| Item
    end

    subgraph Access
        User["User"]
        UserGroup["User Group"]
        Permission["Permission"]
        User -->|member of| UserGroup
        UserGroup -->|parent of| UserGroup
        User -->|granted| Permission
        UserGroup -->|granted| Permission
    end

    subgraph Scope
        Partition["Partition<br/>(hierarchy)"]
        Partition -->|parent of| Partition
    end

    Article -->|belongs to| Partition
    Item -->|belongs to| Partition
    User -->|has access to| Partition
    UserGroup -->|has access to| Partition
    AuditLog["Audit Log"] -->|belongs to| Actor
```

The key separation to keep in mind:

- **Permissions answer "what *actions* may I perform?"** — for example, "create
  items" or "delete articles."
- **Partitions answer "which *data* may I act on?"** — for example, "the
  Warehouse A branch and everything under it."

An operation is allowed only when **both** are satisfied: the actor must hold the
permission for the action *and* have partition access to the data it touches.

## Read next

- [Articles and Items](articles-and-items.md) — the catalog and the physical
  things on the shelves.
- [Supply Orders](supply-orders.md) is the document of stock you expect to
  receive, and the receipts that record what arrived.
- [Partitions](partitions.md) — the hierarchy that scopes all data and the rules
  of access inheritance.
- [Users and User Groups](users-and-groups.md) — accounts, group membership, and
  how access is composed.
- [Permissions](permissions.md) — the actions an actor may perform and how
  direct and inherited grants combine.
- [Events](events.md) — the history of stock and article changes, owned by the entity
  they describe.
- [Audit Logs](audit-logs.md) — what is recorded and how audit visibility
  follows the actor.
