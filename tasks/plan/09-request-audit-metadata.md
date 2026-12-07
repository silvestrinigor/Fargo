# 09 Request metadata in audit logs: source type, IP, LLM flag

Original: `new_request_audit_metadatas.txt`. Verdict: valid. `SourceType` is a prerequisite for the inbox (plan 30).

## Current state

- `AuditLog` has `Metadata` (jsonb, snapshot of the command data), no source or IP.
- `ICurrentActor` (`Application/Common/Actors`) is built from the HTTP user. Check its implementation in
  `Fargo.Api/Hosting` or `Infrastructure/Client` for where request data is read.
- The decorator `AuditCommandHandlerDecorator` is where the new fields are added.

## Plan

1. New enum `AuditSourceType { Http = 1, Integration = 2, System = 3 }` with lookup table `audit_source_types`
   (`EnumLookup`). Add it to `MetadataCatalog` (`AuditSourceTypes`).
2. New request context abstraction in Application: `IRequestContext { AuditSourceType SourceType; IPAddress? IpAddress;
   bool IsLlmRequest; }`. The API implements it from `HttpContext`; workers and the future inbox implement it with their
   own values; the default is `System`. Do not put HTTP types in Application.
3. `AuditLog`: add `SourceType` (required) and `IpAddress` (`System.Net.IPAddress?`, mapped to Postgres `inet`).
   Existing rows migrate to `Http`, `IpAddress = null`.
4. IP: take `HttpContext.Connection.RemoteIpAddress`. Only honor `X-Forwarded-For` when `ForwardedHeaders` middleware is
   configured with known proxies; never trust the raw header (spoofing). Document the proxy requirement. IP is personal
   data: document that, and that it cascades away with the actor.
5. LLM flag: the task asks "header is the best option?". Use a request header `X-Fargo-Client-Kind: llm` is weak (any
   client can lie or omit it). Recommended: no new column; set the flag server-side for requests that come through
   the MCP server, by having `Fargo.Mcp` send a fixed `User-Agent`/`X-Fargo-Client: mcp` header (`Fargo.Client` factory),
   and store it in the audit `Metadata` jsonb as `client = "mcp"`. A per-call LLM claim from the caller is advisory only.
   If you need it queryable, add a nullable `client` string column later.
6. API requests always set `SourceType = Http`; the OutboxRelay and Maintenance workers set `System`
   (but they do not write audit logs today, since `INonAuditedCommand` skips system commands).
7. Query filters: `sourceType` on `GET /audit-logs`. DTO adds `sourceType`, `ipAddress`.
8. CLI/MCP/docs/client regeneration.

## Tests

- Decorator stores `Http` and the IP supplied by a fake `IRequestContext`.
- Spoofed `X-Forwarded-For` ignored without a trusted proxy.
- Migration backfills `Http`.

## Depends on

Same migration as plans 07 and 08. Plan 30 reuses `Integration`.
