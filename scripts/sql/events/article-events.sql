-- Article events and the fields each one changed, newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   article  only this article GUID (default: all articles)
--   days     how far back to look (default 30)
--   limit    rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v days=7 -f scripts/sql/events/article-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _article :article \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?article} THEN :'_article' ELSE '' END AS _article,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    e.occurred_at,
    t.name AS event,
    art.name AS article,
    array_to_string(ae.changed_fields, ', ') AS changed_fields,
    COALESCE(a.nameid, e.actor_guid::text) AS actor,
    ae.article_guid
FROM article_events ae
JOIN events e ON e.guid = ae.guid
JOIN article_event_types t ON t.id = ae.article_event_type
JOIN articles art ON art.guid = ae.article_guid
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_article' = '' OR ae.article_guid = NULLIF(:'_article', '')::uuid)
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
