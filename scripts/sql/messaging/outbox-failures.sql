-- Integration events that failed to publish and are still pending, with the last error, most attempts first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/messaging/outbox-failures.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    o.sequence,
    o.event_type,
    o.attempts,
    o.last_attempt_at,
    o.occurred_at,
    o.last_error,
    o.aggregate_guid
FROM outbox_messages o
WHERE o.processed_at IS NULL
  AND o.attempts > 0
ORDER BY o.attempts DESC, o.sequence
LIMIT :_limit;
