-- The integration events still waiting to be published: how many, how old, and how many failed attempts.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/messaging/outbox-backlog.sql

SELECT
    count(*)                              AS pending,
    count(*) FILTER (WHERE attempts > 0)  AS with_failed_attempts,
    max(attempts)                         AS most_attempts,
    min(occurred_at)                      AS oldest_event,
    now() - min(occurred_at)              AS oldest_waiting
FROM outbox_messages
WHERE processed_at IS NULL;