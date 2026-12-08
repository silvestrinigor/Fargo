-- Inbox messages by status, with the oldest of each, so you can see whether the inbox worker keeps up.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/messaging/inbox-status.sql

SELECT
    s.name AS status,
    count(m.message_id)  AS messages,
    min(m.received_at)   AS oldest_received,
    max(m.received_at)   AS newest_received
FROM inbox_message_statuses s
LEFT JOIN inbox_messages m ON m.status = s.id
GROUP BY s.id, s.name
ORDER BY s.id;