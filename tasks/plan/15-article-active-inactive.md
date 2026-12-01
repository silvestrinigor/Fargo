# 15 Active and inactive articles

Original: `article_inactive_implementation.txt`. Verdict: valid. Do it before article events (`article activated`).

## Current state

- `IsActive` exists on `Actor` and `UserGroup` only, with `PUT /users/{guid}/is-active`, `ActivateUser` etc.
  Use `UserSetActiveCommand` and `UserEndpointRouteBuilderExtension.SetActive` as the template.
- `Article` has no `IsActive`. Items are created in `ItemCreateCommand`; variations, packs and kits in
  `ArticleCreateCommand` using `Article.NewArticleVariation/NewArticlePack/NewArticleKit`.
- The task text says "POST /articles, PUT /articles/<guid>/is-active". Creation is a normal POST that always creates
  an active article; only the PUT toggles it.

## Plan

1. Core: `bool IsActive { get; private set; } = true` on `Article`; `Activate()`/`Deactivate()` idempotent.
   Guard in the domain, not only in handlers:
   - `Item.CreateItem(article)` throws if `!article.IsActive`.
   - `Article.NewArticleVariation/NewArticlePack/NewArticleKit(...)` throw if the source article or any component is inactive.
   - Container allow-list additions of an inactive article: reject too (decide; recommended reject).
2. Permission: new `ActivateArticle` action (next free value; the `ActivateUser` pattern). Add to the permission
   migration so administrators get it.
3. Command `ArticleSetActiveCommand(Guid, bool)`, handler checks permission and access, maps to
   `AuditLogType.ArticleSetActive` (plan 08).
4. Endpoint `PUT /articles/{guid}/is-active` with body `{ "isActive": true }`, same shape as users.
5. Existing items of a deactivated article keep existing and can be moved and deleted. Event-tracked articles: creation
   events are rejected for an inactive article (`ItemEventCreateCommand`). Moves and deletions are allowed so stock can be
   drained. Say this in the docs.
6. Supply orders: `Place` and `Receive` reject lines of inactive articles; adding a line is rejected too.
7. Persistence: column `is_active` default true, migration. DTOs `ArticleDto.isActive`; list filter `isActive`.
8. CLI `fargo article activate|deactivate`; MCP tool `fargo_articles_set_active`; docs.

## Tests

- Domain: item and derived-article creation rejected for inactive; idempotent toggles.
- Handler: permission denied, not found, partition access.
- Supply order and item event paths per item 5-6.

## Depends on

Plan 08 (audit type). Blocks plan 16 (activated/deactivated event types).
