# 11 Deleting an article deletes its events

Original: `article_deletion_removes_all_item_events_from_related_with_that_article.txt`. Verdict: valid.

## Current state

- `ArticleService.ValidateArticleCanBeDeletedAsync` (`Core/Entities/Articles/ArticleService.cs`) blocks deletion if
  `articleRepository.HasItemsAssociatedAsync` is true, or the article is a dependency of another article
  (variation, pack, kit, container allow-list).
- `ArticleDeleteCommandHandler` calls it and then `articleRepository.Remove`.
- `item_events.article_guid` FK is `Restrict`, so deletion fails today when events exist.
- `HasItemsAssociatedAsync` queries `items`. It does not look at events.

## Plan

1. FK to `Cascade` (plan 10 migration). Postgres deletes the events at the database level, so the handler stays small.
2. For an event-tracked article, skip the item-existence query (it can never have `Item` rows: `Item` constructor rejects
   event-tracked articles). Change `ValidateArticleCanBeDeletedAsync`:
   `if (article.TrackingMode == ArticleTrackingMode.Entity && await HasItemsAssociatedAsync(...)) throw`.
3. Entity-tracked articles still cannot be deleted while items exist. Their item events (entity-based creation, move,
   delete events with `ItemGuid`) are removed with the article once the items are gone.
4. Event-tracked stock that is still inside containers is simply deleted with the article. Decide whether to require
   zero stock: recommended no (the task says events are dropped), but record the number of removed events in the
   audit metadata for traceability (`ArticleDeleteCommand` metadata `removedEventCount`).
5. Large deletes: a cascade on millions of rows holds locks. Document it; if needed, move to batched deletes later.
6. Outbox: an `article.deleted` message is still produced (plan 20 keeps this).
7. Document in `docs/concepts/articles-and-items.md` (the task asks that the behavior be documented).

## Tests

- `ArticleService`: event-tracked article with events is deletable; entity article with items is not.
- Infrastructure test on Postgres: events gone after the delete.
- Realtime/outbox: one `article.deleted` message.

## Depends on

Plan 10.
