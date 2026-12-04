# Events

An **event** is a record of something that happened, kept as history. Fargo has
events for the stock of event-tracked articles, and for articles, users, user groups,
service accounts, partitions and containers themselves.

| Events | Path | What they record | Permission |
| --- | --- | --- | --- |
| Article item events | `/article-item-events` | Stock entering, moving between and leaving containers. See [Articles and Items](articles-and-items.md). | Read article item events |
| Article events | `/article-events` | An article was created, edited, activated, deactivated, or had its partitions changed. | Read article events |
| User events | `/user-events` | A user was created, edited, activated, deactivated, had its permissions, user groups or partitions changed, had its password reset, or had its password expiration changed. | Read user events |
| User group events | `/user-group-events` | A user group was created, edited, activated, deactivated, or had its permissions, partitions or parent changed. | Read user group events |
| Service account events | `/service-account-events` | A service account was created, edited, activated, deactivated, had its permissions or partitions changed, or had its secret rotated. | Read service account events |
| Partition events | `/partition-events` | A partition was created, edited, or moved under another parent. | Read partition events |
| Item events | `/item-events` | A container item moved into another capacity band, or an item had its partitions changed. See [Item events](#item-events). | Read item events |

## Rules every event follows

- **Append-only.** An event is never edited or deleted through the API. To correct
  something, do the correct thing and a new event records it. Only the
  [retention](#retention), when it is set, removes old events.
- **Owned by an entity.** Events belong to the entity they describe. Deleting the
  entity deletes its events, which is why there is no "deleted" event: the event
  would go away with the entity. (Deleting the entity is still audited, and
  announced on the outbox.)
- **Visible to whoever can see the entity.** You need the read permission for that
  kind of event and access to a partition of the entity. Events of an article you
  cannot access are not returned.
- **They name the actor.** Every event stores the GUID of the actor that caused it.
  The GUID is a plain value, not a link, so the event stays after the actor is
  deleted and may then name an actor that no longer exists. Events that no user or
  service account caused, such as those written by a background service, carry the
  well-known system actor (`00000000-0000-0000-0000-000000000005`).
- **Same query shape.** Every list is paged, takes `sort`, and filters by actor and
  time period (`periodStart`, `periodEnd`, both inclusive). Oldest events come first
  unless you sort otherwise.

## Article events

| Type | Recorded when |
| --- | --- |
| Created | An article is created. |
| Edited | An article is updated. The event lists the **names** of the fields that changed, such as `name`, `mass` or `lengthX`, never their values. An update that changes nothing records nothing. |
| Activated, Deactivated | An article is activated or deactivated. Setting the state it already has records nothing. |
| PartitionsChanged | The partitions an article belongs to are changed. |

The values of the article are not in the event. Read the article itself for its
current state, and the [audit log](audit-logs.md) for the data a command was sent
with. The list of types is available from the `article-event-types` metadata
catalog.

An article event is not an audit log. An audit log belongs to the actor and goes
with it; an event belongs to the article and goes with it.

## User, user group, service account and partition events

These follow the same rules as article events: an edit lists the names of the
changed fields (for example `nameid`, `firstName` or `description`), never their
values, and setting the active state an entity already has records nothing.
Passwords, password hashes and client secrets are never recorded; a password reset
or a secret rotation is recorded only as having happened.

| Events | Types |
| --- | --- |
| User events | Created, Edited, Activated, Deactivated, PermissionsChanged, UserGroupsChanged, PartitionsChanged, PasswordReset, PasswordExpirationChanged |
| User group events | Created, Edited, Activated, Deactivated, PermissionsChanged, PartitionsChanged, ParentChanged |
| Service account events | Created, Edited, Activated, Deactivated, PermissionsChanged, PartitionsChanged, SecretRotated |
| Partition events | Created, Edited, ParentChanged |

Changing who belongs to a group is recorded on each user, as UserGroupsChanged,
not on the group. Setting or removing a group's parent records ParentChanged;
setting the parent it already has, or removing a parent it does not have, records
nothing. A partition event is visible when you have access to that partition; the
others when you have access to a partition of the user, group or service account.
The types are available from the `user-event-types`, `user-group-event-types`,
`service-account-event-types` and `partition-event-types` metadata catalogs.

## Item events

An **item event** is something that happened to an item itself, as opposed to the stock events of an article.
There are two types: `CapacityChanged` and `PartitionsChanged`.

### Capacity changed

A capacity event says that a container item is fuller or emptier than it
was. It is recorded when the mass inside a container, nested containers included,
moves it into another **capacity band** against the maximum mass of its article.
A container without a maximum mass records none. Only the mass is banded: the volume
of a container has no events.

| Band | Utilization |
| --- | --- |
| None | Below 50%. |
| Half | 50% or more. |
| High | 80% or more: high utilization. |
| Critical | 90% or more: critical utilization. |
| Reached | 100%: capacity reached. |
| Exceeded | Above 100%: capacity exceeded. |

The event holds the previous and the new band, the mass inside the container and
its maximum mass, in the unit of the maximum. The bands and types are available from the `capacity-bands`
and `item-event-types` metadata catalogs.

- **Only a change of band is recorded.** Adding stock inside a band records
  nothing, so a busy container does not flood the history.
- **Going up is reported at once, going down is not.** A container leaves a band
  only when its utilization is 2 percentage points below the threshold of that
  band. A container at 80% that drops to 79% stays in High; at 77.9% it moves to
  Half. This stops a container that hovers around a threshold from reporting
  every time it crosses.
- **The first figure is a starting point.** A container that has just been
  calculated for the first time, for example after Fargo is upgraded, is placed in
  its band without an event.
- **A container is also checked when something inside a container in it
  changes.** Filling a crate moves the band of the shelf that holds it.
- **The system actor records them.** The maintenance service calculates the mass
  in the background, so events appear a few seconds after the change that caused
  them. See [Container usage](articles-and-items.md#container-usage).

### Partitions changed

A partitions event is recorded when the partitions of any item change, container or not,
with `PUT /v1/items/{guid}/partitions`. It holds no band or mass: those fields are `null`. The
actor is the one that changed the partitions, and the event does not say which partitions
were added or removed.

An item event is visible to whoever can access a partition of the item, and is deleted
with it.

## Retention

Events are kept forever unless the `EventRetention` setting is set. It can have a
general value and one value per kind of event (`item`, `article`, `user`,
`user-group`, `service-account`, `partition`, `container`); the kind's own value
wins. With a
value, the maintenance service removes older events about once an hour.

Most events are simply deleted. The stock of an event-tracked article is the sum
of its item events, though, so deleting them would change the stock. Instead,
retention **compacts** them: for each container it replaces the events before the
cutoff with one **opening balance** that holds their net quantity, so the stock
stays exactly the same. For example, if an article had 10 created in container A,
4 moved from A to B and 1 deleted from B, the compaction leaves an opening balance
of 6 in A and one of 3 in B.

What the opening balance tells you:

- Its type is `OpeningBalance`, its actor is the system actor, and it is dated at
  the cutoff.
- Its `compaction` field says why it exists: how many events it replaces, the
  cutoff (`compactedThrough`), the retention used and when the compaction ran.
  `fargo item event list` shows this in the COMPACTED column.

What is lost before the cutoff:

- Who moved what, and when. The opening balance keeps only the net.
- Stock at an earlier instant. The cutoff is the article's **stock history
  horizon**: asking for its inventory at an earlier instant returns
  `400 Bad Request` with the horizon in the message, and so does recording a
  back-dated item event before it.

Events of entity-tracked items are history only (the item itself holds its
location), so they are deleted like other events. Legacy events with no
container, and the stock of deleted containers, do not count in today's stock,
so they get no opening balance.

Compaction is safe under concurrency. Each article is compacted in its own
transaction that holds a lock on the article's stock. Recording an item event
takes the same lock in shared mode, so writers do not wait for each other but
cannot slip a back-dated event behind a compaction. The opening balances are
computed from exactly the rows that were deleted, in one statement. A setting that
would remove existing events needs `acknowledgeDataLoss`. See
[Operations](../server/operations.md#retention).