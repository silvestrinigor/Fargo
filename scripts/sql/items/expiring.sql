-- Items that expired or expire soon, soonest first, and whether the expiry notice was already sent.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   days   how far ahead to look (default 7); items that already expired are always shown
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v days=30 -f scripts/sql/items/expiring.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '7' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    i.expires_at,
    i.expires_at < now() AS already_expired,
    i.expired_notified_at,
    art.name AS article,
    i.guid AS item_guid,
    i.parent_item_container_guid AS container_guid
FROM items i
JOIN articles art ON art.guid = i.article_guid
WHERE i.expires_at IS NOT NULL
  AND i.expires_at <= now() + make_interval(days => :_days)
ORDER BY i.expires_at, i.guid
LIMIT :_limit;
