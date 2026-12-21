-- The latest audit log entries, newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 50)
--
-- Example:
--   psql "$FARGO_DB" -v limit=100 -f scripts/sql/audit-logs/recent.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '50' END AS _limit \gset \\

SELECT
    al.occurred_at,
    t.name   AS type,
    ae.name  AS actor,
    act.name AS actor_type,
    s.name   AS source,
    al.ip_address,
    al.guid
FROM audit_logs al
JOIN audit_log_types    t   ON t.id   = al.audit_log_type
JOIN audit_source_types s   ON s.id   = al.source_type
JOIN actors             a   ON a.guid = al.actor_guid
JOIN entities           ae  ON ae.guid = a.guid
JOIN actor_types        act ON act.id = a.actor_type
ORDER BY al.occurred_at DESC, al.guid
LIMIT :_limit;
