-- Entries of one command type, newest first. Use reference.sql to list the type names.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   type   the type name, such as ArticleCreate or IdentityLogin (required)
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v type=ItemDelete -f scripts/sql/audit-logs/by-type.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit,
       concat_ws(' ', CASE WHEN :{?type} THEN NULL ELSE 'Set the type: \set type <name>   (see reference.sql)' END) AS _missing \gset \\
\echo :_missing \\

\if :{?type} \\
SELECT
    al.occurred_at,
    t.name   AS type,
    a.nameid AS actor,
    s.name   AS source,
    al.ip_address,
    al.metadata,
    al.guid
FROM audit_logs al
JOIN audit_log_types    t ON t.id   = al.audit_log_type
JOIN audit_source_types s ON s.id   = al.source_type
JOIN actors             a ON a.guid = al.actor_guid
WHERE t.name = :'type'
  AND al.occurred_at >= now() - make_interval(days => :_days)
ORDER BY al.occurred_at DESC, al.guid
LIMIT :_limit;
\endif
