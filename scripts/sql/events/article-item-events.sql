-- Stock movements of articles: added, removed, moved, lost, found and opening balances, with the quantity.
-- Newest first, by the time the stock change was produced.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   article  only this article GUID (default: all articles)
--   days     how far back to look (default 30)
--   limit    rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v article=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/events/article-item-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _article :article \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?article} THEN :'_article' ELSE '' END AS _article,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    x.produced_at,
    t.name AS event,
    art.name AS article,
    x.quantity,
    x.item_guid,
    x.from_item_container_guid AS from_container,
    x.to_item_container_guid   AS to_container,
    COALESCE(a.nameid, e.actor_guid::text) AS actor
FROM article_item_events x
JOIN events e ON e.guid = x.guid
JOIN article_item_event_types t ON t.id = x.article_item_event_type
JOIN articles art ON art.guid = x.article_guid
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE x.produced_at >= now() - make_interval(days => :_days)
  AND (:'_article' = '' OR x.article_guid = NULLIF(:'_article', '')::uuid)
ORDER BY x.produced_at DESC, x.guid
LIMIT :_limit;
