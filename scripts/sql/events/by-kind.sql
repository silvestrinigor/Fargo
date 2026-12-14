-- The events of one kind, newest first. The kinds are the names in the event_types table: Item, Article, User,
-- UserGroup, ServiceAccount, Partition and Container (database/lookups.sql lists them).
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   kind   the kind name (required)
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v kind=Partition -f scripts/sql/events/by-kind.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit,
       concat_ws(' ', CASE WHEN :{?kind} THEN NULL ELSE 'Set the kind: \set kind <name>   (see database/lookups.sql, table event_types)' END) AS _missing \gset \\
\echo :_missing \\

\if :{?kind} \\
SELECT
    e.occurred_at,
    et.name AS kind,
    COALESCE(a.nameid, e.actor_guid::text) AS actor,
    e.guid
FROM events e
JOIN event_types et ON et.id = e.event_type
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE et.name = :'kind'
  AND e.occurred_at >= now() - make_interval(days => :_days)
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
\endif
