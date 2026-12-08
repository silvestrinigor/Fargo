-- Sessions that wait for another session, with the session that blocks them.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/database/locks.sql

SELECT
    blocked.pid                     AS blocked_pid,
    now() - blocked.query_start     AS waiting_for,
    left(blocked.query, 200)        AS blocked_query,
    blocking.pid                    AS blocking_pid,
    blocking.state                  AS blocking_state,
    now() - blocking.xact_start     AS blocking_transaction_age,
    left(blocking.query, 200)       AS blocking_query
FROM pg_stat_activity blocked
CROSS JOIN LATERAL unnest(pg_blocking_pids(blocked.pid)) AS b(pid)
JOIN pg_stat_activity blocking ON blocking.pid = b.pid
WHERE blocked.datname = current_database()
ORDER BY blocked.query_start;