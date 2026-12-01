# Audit Logs

An **audit log** is an immutable record of a command an actor executed: who did
what, and when. Fargo writes an audit log for every command that changes the
system, so the history of the data is always attributable.

## What is recorded

Each audit log captures:

- the **actor** that executed the command (its identifier; the actor type is
  not stored, read it from the actor),
- the **type** of the command. There is one audit log type per command, such as
  `ArticleCreate` or `UserSetPermissions`; the list is available from the
  `audit-log-types` metadata catalog,
- the **time** the command was executed,
- the **source** of the command: `Http` for an API request, `Integration` for a
  message from an external integration, and `System` for an internal background
  operation (the `audit-source-types` catalog lists them),
- the **IP address** the request came from, when it is known. Behind a reverse
  proxy it is the client address only when the server is configured with the
  proxy as a trusted forwarded-headers source; the `X-Forwarded-For` header is
  never trusted on its own. Like the actor, the address is removed with it,
- whether the caller **declared the request was made by an LLM agent**. A client
  declares it with the `X-Fargo-Client-Kind: llm` request header, and the MCP
  server sends it on every call. The server cannot verify it, so treat it as a
  hint rather than proof, and
- a **metadata** bag with the data of the command, such as the affected entity
  and which fields it changed.

Audit logs are never modified through the API. One is removed when its actor is
deleted (see below), or when it is older than the audit log retention, if one is
set (see [Retention](#retention)).

## Metadata

The metadata bag is an open, typed set of values that records the meaningful
details of a change so it can be understood later without guessing. Values can
be strings, numbers, booleans, null, nested objects, or arrays — enough to
capture things like which fields changed, which partitions or permissions were
added or removed, which container an item moved into, or that a password was
changed (the password value itself is never recorded).

The goal is that an audit entry carries enough context to answer "what exactly
did the actor change?" on its own.

## Ownership and access: audit logs belong to the actor

This is the key rule for audit logs:

> **An audit log belongs to the actor that executed the command. It is visible
> to the actors who can access that actor.**

An audit log does not get partitions of its own, and it is not tied to the entity
it changed. So:

- **Deleting an actor deletes its audit logs.** When a user or service account is
  deleted, every audit log it produced is deleted with it. The audit log of the
  *deletion itself* is kept, because it belongs to the actor that deleted. If an
  actor deletes itself, that entry goes too.
- An actor can always read its own audit logs.
- An actor can read the audit logs of another actor when it can
  [access](partitions.md) at least one partition that other actor belongs to. An
  actor with access to the global partition can read all of them.
- An audit log of an actor you cannot access is reported as not found.

The practical consequence: a user confined to one branch sees what the actors of
that branch did. They cannot read the audit trail of actors in partitions they
have no access to.

## Reading audit logs

Reading audit logs requires the dedicated **read audit logs**
[permission](permissions.md); it is not implied by any edit right. Without it the
request is rejected. With it, the visibility rule above still applies, so results
contain only the audit logs of actors the reader can access.

Audit logs can be listed and filtered by actor, by actor type, by audit log type,
by source, and by time period. They are returned newest first by default, and the list can be sorted by
`occurredat`, `actorguid` or `auditlogtype`, prefixed with `-` for descending
(for example `sort=occurredat`).

## Retention

Audit logs are kept forever unless the `AuditLogRetention` setting is set. With
a value, the maintenance service deletes the audit logs older than it about once
an hour. The purge itself writes no audit log. Changing the setting is audited,
and that entry is subject to the same retention later.

Set it with `PUT /v1/settings/AuditLogRetention` or
`fargo setting set audit-log-retention --days 730`. A value that would delete
existing audit logs needs `acknowledgeDataLoss`. See
[Operations](../server/operations.md#retention).