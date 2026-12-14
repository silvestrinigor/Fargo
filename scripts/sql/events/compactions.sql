-- The runs that compacted old stock events of articles, newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/events/compactions.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    c.performed_at,
    art.name AS article,
    c.compacted_event_count,
    c.compacted_through,
    c.retention_period
FROM article_item_event_compactions c
JOIN articles art ON art.guid = c.article_guid
ORDER BY c.performed_at DESC, c.guid
LIMIT :_limit;
