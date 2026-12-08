-- Inbox messages that failed, with the error, newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   days   how far back to look (default 7)
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/messaging/inbox-failures.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '7' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    m.received_at,
    m.message_type,
    a.nameid AS actor,
    m.correlation_id,
    m.error,
    m.message_id
FROM inbox_messages m
JOIN inbox_message_statuses s ON s.id = m.status
LEFT JOIN actors a ON a.guid = m.actor_guid
WHERE s.name = 'Failed'
  AND m.received_at >= now() - make_interval(days => :_days)
ORDER BY m.received_at DESC, m.message_id
LIMIT :_limit;
