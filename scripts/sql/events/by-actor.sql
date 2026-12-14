-- The events one actor caused, newest first. The actor is found by its nameid. An event keeps the actor's guid
-- even after the actor is deleted, so a deleted actor has no nameid here.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   actor  the nameid of the actor (required)
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v actor=admin -f scripts/sql/events/by-actor.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit,
       concat_ws(' ', CASE WHEN :{?actor} THEN NULL ELSE 'Set the actor: \set actor <nameid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?actor} \\
SELECT
    e.occurred_at,
    et.name AS kind,
    e.guid
FROM events e
JOIN event_types et ON et.id = e.event_type
JOIN actors a ON a.guid = e.actor_guid
WHERE a.nameid = :'actor'
  AND e.occurred_at >= now() - make_interval(days => :_days)
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
\endif
