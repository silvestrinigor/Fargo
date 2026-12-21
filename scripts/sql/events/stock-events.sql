-- Stock events of containers: added, removed, moved to and from, lost, found, consumed, produced and opening
-- balances, with the quantity and whether it increased or decreased the container's own stock. Newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   article    only this article GUID (default: all articles)
--   container  only this container GUID (default: all containers)
--   days       how far back to look (default 30)
--   limit      rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v article=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/events/stock-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _article :article \\
\set _container :container \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?article} THEN :'_article' ELSE '' END AS _article,
       CASE WHEN :{?container} THEN :'_container' ELSE '' END AS _container,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    e.occurred_at,
    t.name AS event,
    art.name AS article,
    s.quantity,
    se.name AS effect,
    s.container_guid AS container,
    s.correlation_guid AS correlation,
    COALESCE(a.name, e.actor_guid::text) AS actor
FROM stock_events s
JOIN events e ON e.guid = s.guid
JOIN stock_event_types t ON t.id = s.stock_event_type
JOIN stock_effects se ON se.id = s.stock_effect
JOIN entities art ON art.guid = s.article_guid
LEFT JOIN entities a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_article' = '' OR s.article_guid = NULLIF(:'_article', '')::uuid)
  AND (:'_container' = '' OR s.container_guid = NULLIF(:'_container', '')::uuid)
ORDER BY e.occurred_at DESC, s.stock_effect DESC, e.guid
LIMIT :_limit;