-- Entries the caller declared were made by an LLM agent, newest first. The caller sets the flag, so treat
-- it as a hint, not proof.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/audit-logs/llm-requests.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    al.occurred_at,
    a.nameid AS actor,
    t.name   AS type,
    s.name   AS source,
    al.ip_address,
    al.metadata,
    al.guid
FROM audit_logs al
JOIN audit_log_types    t ON t.id   = al.audit_log_type
JOIN audit_source_types s ON s.id   = al.source_type
JOIN actors             a ON a.guid = al.actor_guid
WHERE al.is_llm_request
  AND al.occurred_at >= now() - make_interval(days => :_days)
ORDER BY al.occurred_at DESC, al.guid
LIMIT :_limit;
