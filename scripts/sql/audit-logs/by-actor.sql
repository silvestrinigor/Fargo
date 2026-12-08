-- What one actor did, newest first. The actor is a user or a service account, found by its nameid.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   actor  the nameid of the actor (required)
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v actor=admin -v days=7 -f scripts/sql/audit-logs/by-actor.sql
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
    al.occurred_at,
    t.name AS type,
    s.name AS source,
    al.ip_address,
    al.is_llm_request,
    al.metadata,
    al.guid
FROM audit_logs al
JOIN actors             a ON a.guid = al.actor_guid
JOIN audit_log_types    t ON t.id   = al.audit_log_type
JOIN audit_source_types s ON s.id   = al.source_type
WHERE a.nameid = :'actor'
  AND al.occurred_at >= now() - make_interval(days => :_days)
ORDER BY al.occurred_at DESC, al.guid
LIMIT :_limit;
\endif
