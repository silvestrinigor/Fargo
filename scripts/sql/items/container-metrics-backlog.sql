-- How many containers wait for their metrics to be recalculated, and for how long.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/items/container-metrics-backlog.sql

SELECT
    count(*)                 AS pending,
    min(marked_at)           AS oldest_marked_at,
    max(marked_at)           AS newest_marked_at,
    now() - min(marked_at)   AS oldest_waiting
FROM item_container_metrics_dirty;