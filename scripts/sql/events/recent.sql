-- The latest events of every kind (items, articles, users, groups, partitions, ...), newest first. An event is a
-- record of a change to an entity. Use the other scripts in this folder for the details of each kind.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   days   how far back to look (default 7)
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -v days=1 -f scripts/sql/events/recent.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '7' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    e.occurred_at,
    et.name AS kind,
    COALESCE(a.nameid, e.actor_guid::text) AS actor,
    e.guid
FROM events e
JOIN event_types et ON et.id = e.event_type
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
