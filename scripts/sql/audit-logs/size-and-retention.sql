-- How big the audit log is and how far back it goes, to compare with the audit log retention setting.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/audit-logs/size-and-retention.sql

SELECT
    count(*)                                                AS entries,
    min(occurred_at)                                        AS oldest,
    max(occurred_at)                                        AS newest,
    pg_size_pretty(pg_total_relation_size('audit_logs'))    AS total_size,
    pg_size_pretty(pg_relation_size('audit_logs'))          AS table_size
FROM audit_logs;