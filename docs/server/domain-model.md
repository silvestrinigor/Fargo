# Domain Model

The domain lives in `Fargo.Core` and has no dependencies on persistence or the
web host. This page describes the core concepts, how they relate, the
enumerations that classify them, and the rules the domain enforces.

For type-level detail, browse the generated
[.NET API Reference](~/api/index.md) under the `Fargo.Core` namespaces.

## Entities

Every domain entity has a `Guid` identity (`IEntity`) and reports its kind
(`IEntityTyped.GetEntityType()`).

| Concept | Description |
| --- | --- |
| **Article** | A product definition in the catalog. Has a type, a tracking mode (entity or event), an optional external id (the identifier in another system), dimensions, mass, color, and shelf life. |
| **Item** | A physical instance of an **entity-tracked** article. May live inside a container item. Its creation, moves, loss and deletion are recorded as item events. A component consumed into a kit item has the status `Consumed` and lives inside the kit item. |
| **ItemEvent** | Something that happened to an item, owned by the item and deleted with it: created, moved, lost, found, expired, fixed, partitions changed, or (for a container) its capacity band changed. A correlation guid joins an item's own event to the stock events of its containers. |
| **StockEvent** | A change to the **own stock** of a container of an event-tracked article: a positive quantity that increased or decreased it, and when. Owned by the container and deleted with it, these events are the source of event-based inventory. A move is one stock event per container, and the events of one operation (a move, a kit assembly) share a correlation guid. |
| **Partition** | A node in the access hierarchy. Scopes which actors can see which entities. |
| **Actor** | An identity that authenticates and acts, carrying the authorization state shared by every kind of identity: directly granted **permissions**, partition **membership**, and partition **access**. Its kind (`ActorType`) is either a **User** or a **ServiceAccount**. |
| **User** | The user-specific data owned by a user actor: its nameid, optional profile fields, authentication details, and user-group memberships. |
| **ServiceAccount** | The service-account-specific data owned by a service-account actor: its client id, hashed secret, and token-invalidation version. A non-interactive machine identity. |
| **UserGroup** | A collection of users that share permissions and partition access. Groups can be nested. |
| **AuditLog** | An immutable record of a command an actor executed. |

> At runtime, authorization is evaluated against a `ResolvedActor` — the
> resolved view of an actor's effective permissions and accessible partitions,
> returned by `IActorRepository`. It is distinct from the persisted `Actor` entity.

## Relationships

```mermaid
flowchart TD
    Partition["Partition<br/>(hierarchy)"]
    Article["Article"]
    Item["Item"]
    ItemEvent["ItemEvent"]
    StockEvent["StockEvent"]
    Actor["Actor"]
    User["User"]
    ServiceAccount["ServiceAccount"]
    UserGroup["UserGroup"]
    AuditLog["AuditLog"]

    Partition -->|parent of| Partition
    Article -->|belongs to| Partition
    Item -->|instance of| Article
    Item -->|belongs to| Partition
    Item -->|contained in| Item
    ItemEvent -->|history of| Item
    StockEvent -->|stock of| Item
    StockEvent -->|stock of| Article
    Actor -->|is a| User
    Actor -->|is a| ServiceAccount
    Actor -->|has access to| Partition
    Actor -->|member of| Partition
    User -->|member of| UserGroup
    UserGroup -->|parent of| UserGroup
    UserGroup -->|has access to| Partition
    AuditLog -->|belongs to| Actor
```

## Partitions and access inheritance

Partitions form a hierarchy with a single **global partition** at the root
(identified by a well-known GUID; its `ParentPartitionGuid` is `null`). Every
other partition has a parent.

Access inheritance flows **from parent to child, never from child to parent**:

- A user with access to a partition can also access entities in that
  partition's descendants.
- A user with access only to a child partition cannot access the parent or
  sibling branches.
- The global partition sits above everything; access to it is reserved for
  highly privileged users.

The domain guards the hierarchy's local invariants — the global partition cannot
have a parent, and a partition cannot be its own parent. Validating the overall
hierarchy (for example, detecting cycles) is done in the application layer before
a parent is assigned.

An actor's access check is simple: a resource is accessible if it has no
partitions, or if any of its partitions is one the actor can access.

## Value objects

Validated value objects wrap primitive data so invalid values cannot exist in
the domain: `Name`, `Description`, `Nameid`, `FirstName`, `LastName`. Physical
quantities use [UnitsNet](https://github.com/angularsen/UnitsNet) types such as
`Mass` and `Length` in code, restricted to the units in `MeasurementUnits`. They are stored as
a value column and a unit column (`MassUnitType`, `LengthUnitType`, with the `unit_mass_types`/
`unit_length_types` reference tables), plus a generated column in grams or millimeters
for queries. The unit numbers are only stored; the API uses the abbreviations.

## Audit logs

An audit log is created for every command that changes the system. It captures the
acting actor, the [`AuditLogType`](xref:Fargo.Core.Audits.AuditLogType), the command
name, the time, and a metadata bag describing the change. An audit log belongs to
its actor: it is deleted when the actor is deleted, and it is visible to the
actors that can access that actor. Metadata is an open set of typed
values (string, number, boolean, null, object, array).

See [Persistence](persistence.md#audit-logs) for how audit logs and their
metadata are stored.
