# 23 Unit relative value (`UnitValueScore`)

Original: `article_unit_relative_value.txt`. Verdict: valid, independent and small.

## Current state

`Article` has no value or cost concept (FEATURE-GAPS GAP-07 says no money). The task adds an abstract 1 to 10 score,
nullable, editable.

## Plan

1. Core: `int? UnitValueScore` on `Article`, `SetUnitValueScore(int? score)` validates `1..10` and throws
   `FargoCoreException` otherwise. Add a `UnitValueScore` constants class or `const Min = 1, Max = 10`.
2. Persistence: nullable `smallint` column with a check constraint `unit_value_score between 1 and 10`. Migration adds
   it, default null.
3. Application: add to `ArticleCreateDto`/`ArticleUpdateDto`/`ArticleDto`. Update semantics for `ArticleUpdateDto`:
   look at how `ShelfLife` handles "not sent" vs "set to null" in `ArticleUpdateCommand` and do the same, so a client can
   clear the score.
4. Edit uses the existing `EditArticle` permission. It is covered by the article `Edited` event (plan 16) and the audit
   metadata automatically.
5. Endpoints: no new routes. Clients: regenerate; CLI `fargo article create/update --unit-value-score`; MCP argument.
6. Docs: `docs/concepts/articles-and-items.md` (state clearly it is relative, not money, not priority).
7. Optional later: filter/sort lists by it (not requested; do not add now).

## Tests

- Core: accepts 1 and 10, rejects 0, 11, -1; null clears.
- Handler update paths; DB check constraint rejects out of range with raw SQL.

## Depends on

None.
