-- Entries whose metadata has a top-level key, optionally with a given text value, newest first.
-- The metadata is the data of the command, as a JSON object. There is no index on it, so keep the window short.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   key    the metadata key to read (required)
--   value  only entries whose key has this text value (default: any value)
--   days   how far back to look (default 7)
--   limit  rows to show (default 100)
--
-- For a nested key, change the expression to metadata #>> '{Parent,Child}'. To match a whole fragment, use
-- metadata @> '{"Key": "text"}'.
--
-- Example:
--   psql "$FARGO_DB" -v key=Name -v value=Rice -f scripts/sql/audit-logs/metadata-search.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _value :value \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?value} THEN :'_value' ELSE '' END AS _value,
       CASE WHEN :{?days} THEN :'_days' ELSE '7' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit,
       concat_ws(' ', CASE WHEN :{?key} THEN NULL ELSE 'Set the key: \set key <metadata key>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?key} \\
SELECT
    al.occurred_at,
    t.name   AS type,
    a.nameid AS actor,
    al.metadata ->> :'key' AS value,
    al.guid
FROM audit_logs al
JOIN audit_log_types t ON t.id   = al.audit_log_type
JOIN actors          a ON a.guid = al.actor_guid
WHERE al.occurred_at >= now() - make_interval(days => :_days)
  AND jsonb_exists(al.metadata, :'key')
  AND (:'_value' = '' OR al.metadata ->> :'key' = :'_value')
ORDER BY al.occurred_at DESC, al.guid
LIMIT :_limit;
\endif
