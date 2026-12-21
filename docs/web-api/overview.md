# Web API Overview

The Fargo Web API is a REST API over HTTP that returns JSON. This page explains
the conventions that apply across all endpoints. For the full, generated list of
endpoints, request parameters, and response schemas, see the
[API Reference](reference/fargo.swagger.json).

## Base address

All endpoints are served relative to the HTTP API's base address (for example
`https://localhost:7563` in local development).

## Versioning

Every endpoint is versioned through a required `v{version}` segment at the start
of its path — for example `GET /v1/articles`. The current version is **v1**.

Versioning is **per endpoint**: an endpoint advertises only the versions it
actually implements. When a single endpoint gets a breaking change it gains a
new version (for example `v2`) while every other endpoint stays on `v1`, so a
request to a version an endpoint does not implement returns `404 Not Found`.
This lets clients migrate one call at a time instead of all at once.

Each version has its own OpenAPI document, served at `/openapi/v{version}.json`
(for example `/openapi/v1.json`). Responses also carry an
`api-supported-versions` header listing the versions the endpoint supports.

## Resources

The API is organized around these resource groups (shown at the current `v1`):

| Group | Base path | Description |
| --- | --- | --- |
| Identity | `/v1/identity` | Authentication: login, logout, token refresh, password change, `GET /v1/identity/me` for who the caller is, and `GET /v1/identity/access` for the caller's permissions and accessible partitions. |
| Articles | `/v1/articles` | Product catalog definitions. `POST /v1/articles` creates a default article; `POST /v1/articles/variation`, `/pack`, `/kit` and `/container` create the other article types, each taking only the fields valid for that type. See [Articles and items](../concepts/articles-and-items.md). |
| Items | `/v1/items` | Physical instances of articles and their locations. `POST /v1/items/assemble` and `POST /v1/items/disassemble` build an entity-tracked kit or pack from its component items and take it apart. See [Assembling kits and packs](../concepts/articles-and-items.md#assembling-and-disassembling-kits-and-packs). |

| Article events | `/v1/article-events` | History of what happened to articles: created, edited, activated, deactivated, partitions changed. |
| User, user group, service account and partition events | `/v1/user-events`, `/v1/user-group-events`, `/v1/service-account-events`, `/v1/partition-events` | History of what happened to each of these entities. See [Events](../concepts/events.md). |
| Item events | `/v1/item-events` | History of items: created, moved, lost, found, expired, fixed, partitions changed, and the capacity bands of a container. See [Events](../concepts/events.md). |
| Stock events | `/v1/stock-events` | The stock of event-tracked articles in each container. `POST /v1/stock-events/added`, `removed`, `moved`, `lost`, `found`, `assembled` and `disassembled` record stock. See [Stock events](../concepts/events.md#stock-events). |
| Partitions | `/v1/partitions` | The hierarchy used to scope and group data. |
| Users | `/v1/users` | User accounts. |
| User groups | `/v1/user-groups` | Collections of users that share permissions. |
| Audit logs | `/v1/audit-logs` | Immutable record of changes. |
| System settings | `/v1/system/settings` | Retention and per-event-type outbox publication. See [Operations](../server/operations.md#retention) and [Integration events](../server/integration-events.md#turning-events-off). |
| Metadata | `/v1/metadata/{catalog}` | Read-only lists of the numeric codes (id and name) of entity types, audit log types, action types and other enumerations. |

## Authentication

Most endpoints require a bearer token. Obtain one by posting credentials to
`POST /v1/identity/login`, then send it on subsequent requests:

```http
Authorization: Bearer <access-token>
```

Tokens expire; use `POST /v1/identity/refresh` with your refresh token to obtain
a new access token without logging in again.

A request without a valid token receives `401 Unauthorized`. A request from an
authenticated actor that lacks permission for the action receives
`403 Forbidden`.

## Pagination

List endpoints accept `page` and `limit` query parameters:

- `page` — 1-based page number.
- `limit` — maximum number of items per page.

## List and detail responses

A list endpoint returns a summary of each item: the columns of the resource itself, read from one table. The full
resource, with its collections and related parts, comes from the get-by-guid endpoint (and, for articles, the
get-by-external-id endpoint).

| Resource | In the list | Only in the get-by-guid response |
| --- | --- | --- |
| Articles | guid, name, description, external id, article type, tracking mode, active flag, color, unit value score | shelf life, mass, dimension, variation, pack, kit components, container, partitions |
| Items | guid, article, parent container, fixed flag, status, produced at, expires at | partitions, whether the item is inside a lost container |
| Users | guid, nameid, first and last name, description, active flag, admin flag | authentication settings, permissions, partitions, partition accesses, user groups |
| User groups | guid, nameid, description, active flag, administrators flag, parent group | permissions, partitions, partition accesses |
| Service accounts | guid, client id, description, active flag | permissions, partitions, partition accesses |
| Supply orders | guid, reference, description, status, created at, placed at, receiving container | partitions, lines |
| Partitions | the full resource (it has no collections) | none |

The sort and search parameters work on the same fields as before.
## Sorting and search

List endpoints accept two optional query parameters:

- `sort` — the field to order by. Prefix with `-` for descending order
  (for example `sort=name` ascending, `sort=-name` descending). Each resource
  accepts a fixed set of sort fields; requesting an unknown field returns
  `400 Bad Request` with the list of allowed fields. Results always have a
  stable secondary order by GUID, so paging is deterministic. When `sort` is
  omitted, each resource keeps its natural default order.
- `search` — case-insensitive text matched as a substring against the resource's
  natural text field(s): article/partition name and description, user and user
  group nameid, and the article external id for items. The total count reflects the
  search filter.

Example: `GET /v1/articles?search=bolt&sort=-name&page=1&limit=20`.

## Partition filtering

List endpoints that return partitioned data accept
`childOfAnyOfThesePartitions` — one or more partition GUIDs that scope the
results to those partitions and their descendants.

## Errors

Errors are returned as [RFC 7807 problem details](https://datatracker.ietf.org/doc/html/rfc7807)
with `Content-Type: application/problem+json`. A typical body:

```json
{
  "status": 403,
  "title": "Permission denied.",
  "detail": "Action 'CreatePartition' permission denied for actor '...' of type 'User'.",
  "instance": "/v1/partitions",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "errorType": 3,
  "errorCode": "Actor.PermissionDenied",
  "parameters": { "actionType": 15 }
}
```

Every error response has `status`, `title`, `instance` and `traceId`, whether
the API or the framework wrote it. `traceId` is the same value as the
`X-Request-Id` response header; quote it when reporting a problem. `errorType`
and other members, such as `entityGuid` or `actorGuid`, appear where they
apply.

Every error from the API also has `errorCode`, a stable code to word the error
by, and `parameters` with the values it reports. A rejected value in a request
body also has `errorDetails`, which names the field. `detail` is English text
meant for people and logs; a client that shows errors to users, for example in
another language, words them from `errorCode` and falls back to `errorType`
and the status for a code it does not know. The codes and their parameters are
in [Error codes](error-codes.md) and at `GET /v1/metadata/error-codes`.

Common status codes:

| Status | Meaning |
| --- | --- |
| `200 OK` | The request succeeded and a body is returned. |
| `201 Created` | The request created a resource. The `Location` header is its address and the body is its identifier. |
| `204 No Content` | The request succeeded with no body (e.g. an empty list or a successful update/delete). |
| `400 Bad Request` | The request was malformed or failed validation. |
| `401 Unauthorized` | Authentication is required, missing, or expired. |
| `403 Forbidden` | The authenticated actor lacks permission. |
| `404 Not Found` | The requested resource does not exist or is not accessible. |
| `409 Conflict` | The request conflicts with the current state, for example a duplicate or a concurrent change. |
| `422 Unprocessable Content` | An idempotency key was reused for a different endpoint. |
| `429 Too Many Requests` | A rate limit was exceeded. The `Retry-After` header says how long to wait. |

## Creating resources

Creating a resource returns `201 Created`. The body is the identifier of the
new resource, and the `Location` header is its address:

```http
HTTP/1.1 201 Created
Location: /v1/articles/3f2b8c1e-9d4a-4b7e-8c2f-1a5d6e7f8091
Content-Type: application/json

"3f2b8c1e-9d4a-4b7e-8c2f-1a5d6e7f8091"
```

Creating a service account returns its identifier and client secret in the
body. The stock requests under `POST /v1/stock-events/` return `200 OK` with the
identifier of the recorded event, or the correlation guid of a move or an
assembly, since an event has no address of its own.

## Response headers

| Header | Where | Meaning |
| --- | --- | --- |
| `X-Request-Id` | Every response | The trace id of the request, the same as `traceId` in an error body. |
| `Location` | `201 Created` | The address of the new resource. |
| `Retry-After` | `429 Too Many Requests`, and a `409 Conflict` for a request that raced another with the same idempotency key | Whole seconds to wait before retrying. |
| `Idempotency-Replayed` | Replayed idempotent requests | `true` when the response is the stored result of an earlier request. See [Idempotency Keys](idempotency.md). |
| `api-supported-versions` | Every versioned endpoint | The versions the endpoint supports. |
| `Cache-Control` | Every response | `no-store`: responses are not cached unless an endpoint says otherwise. |
| `X-Content-Type-Options` | Every response | `nosniff`. |

## Idempotency

A few endpoints that create stock accept an `Idempotency-Key` header, so a
retried request is not applied twice. See [Idempotency Keys](idempotency.md).

## Rate limiting

Authentication endpoints and general authenticated traffic are rate limited.
Exceeding a limit returns `429 Too Many Requests` with a problem details body
and a `Retry-After` header. Repeated failed logins for one account return the
same status and header.

## Next steps

- [Getting Started](getting-started.md) — authenticate and make your first calls.
- [Idempotency Keys](idempotency.md) — retry the requests that create stock safely.
- [API Reference](reference/fargo.swagger.json) — the complete, generated endpoint reference.
