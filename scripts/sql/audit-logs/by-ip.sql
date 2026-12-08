-- Entries that came from an address or a network, newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   network  an address or CIDR network, such as 203.0.113.7 or 10.0.0.0/8 (required)
--   days     how far back to look (default 30)
--   limit    rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v network=10.0.0.0/8 -f scripts/sql/audit-logs/by-ip.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit,
       concat_ws(' ', CASE WHEN :{?network} THEN NULL ELSE 'Set the network: \set network <address or CIDR>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?network} \\
SELECT
    al.occurred_at,
    al.ip_address,
    a.nameid AS actor,
    t.name   AS type,
    s.name   AS source,
    al.guid
FROM audit_logs al
JOIN audit_log_types    t ON t.id   = al.audit_log_type
JOIN audit_source_types s ON s.id   = al.source_type
JOIN actors             a ON a.guid = al.actor_guid
WHERE al.ip_address <<= :'network'::inet
  AND al.occurred_at >= now() - make_interval(days => :_days)
ORDER BY al.occurred_at DESC, al.guid
LIMIT :_limit;
\endif
