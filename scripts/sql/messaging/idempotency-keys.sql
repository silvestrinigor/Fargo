-- The stored idempotency keys by command: how many, how many already expired, and the oldest. Expired keys are
-- removed by the maintenance service.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/messaging/idempotency-keys.sql

SELECT
    command_name,
    count(*)                                  AS keys,
    count(*) FILTER (WHERE expires_at <= now()) AS expired,
    min(created_at)                           AS oldest,
    max(created_at)                           AS newest
FROM idempotency_keys
GROUP BY command_name
ORDER BY keys DESC, command_name;