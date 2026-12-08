-- The audit log type and source names and the numbers stored for them.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/audit-logs/reference.sql

SELECT id, name FROM audit_log_types ORDER BY id;

SELECT id, name FROM audit_source_types ORDER BY id;