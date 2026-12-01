# Events

An **event** is a record of something that happened, kept as history. Fargo has
events for the stock of event-tracked articles, and for articles, users, user groups,
service accounts and partitions themselves.

| Events | Path | What they record | Permission |
| --- | --- | --- | --- |
| Item events | `/item-events`, `/articles/{articleGuid}/item-events` | Stock entering, moving between and leaving containers. See [Articles and Items](articles-and-items.md). | Read item events |
| Article events | `/article-events` | An article was created, edited, activated, deactivated, or had its partitions changed. | Read article events |
| User events | `/user-events` | A user was created, edited, activated, deactivated, had its permissions, user groups or partitions changed, had its password reset, or had its password expiration changed. | Read user events |
| User group events | `/user-group-events` | A user group was created, edited, activated, deactivated, or had its permissions, partitions or parent changed. | Read user group events |
| Service account events | `/service-account-events` | A service account was created, edited, activated, deactivated, had its permissions or partitions changed, or had its secret rotated. | Read service account events |
| Partition events | `/partition-events` | A partition was created, edited, or moved under another parent. | Read partition events |

## Rules every event follows

- **Append-only.** An event is never edited or deleted through the API. To correct
  something, do the correct thing and a new event records it.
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