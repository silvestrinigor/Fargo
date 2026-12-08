-- How many items each article has, split by status, biggest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/articles/items-per-article.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    art.name AS article,
    count(*) AS items,
    count(*) FILTER (WHERE s.name = 'Active') AS active,
    count(*) FILTER (WHERE s.name = 'Lost')   AS lost,
    count(*) FILTER (WHERE i.expires_at < now()) AS expired
FROM items i
JOIN articles art ON art.guid = i.article_guid
JOIN item_status_types s ON s.id = i.status
GROUP BY art.guid, art.name
ORDER BY items DESC, art.name
LIMIT :_limit;
