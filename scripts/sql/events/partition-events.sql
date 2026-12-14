-- Partition events and the fields each one changed, newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   partition  only this partition GUID (default: all partitions)
--   days       how far back to look (default 30)
--   limit      rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v days=90 -f scripts/sql/events/partition-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _partition :partition \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?partition} THEN :'_partition' ELSE '' END AS _partition,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    e.occurred_at,
    t.name AS event,
    p.name AS partition,
    array_to_string(pe.changed_fields, ', ') AS changed_fields,
    COALESCE(a.nameid, e.actor_guid::text) AS actor,
    pe.partition_guid
FROM partition_events pe
JOIN events e ON e.guid = pe.guid
JOIN partition_event_types t ON t.id = pe.partition_event_type
JOIN partitions p ON p.guid = pe.partition_guid
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_partition' = '' OR pe.partition_guid = NULLIF(:'_partition', '')::uuid)
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
