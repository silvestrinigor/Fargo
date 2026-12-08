-- Indexes that were never used since the statistics were last reset, biggest first. Unique and primary key
-- indexes are left out because they enforce rules. Check the reset time before dropping anything: a recent
-- reset or restart means the index may simply not have been needed yet.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   schema  the schema to look at (default public)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/database/unused-indexes.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema \gset \\

SELECT
    s.relname      AS table_name,
    s.indexrelname AS index_name,
    pg_size_pretty(pg_relation_size(s.indexrelid)) AS size,
    (SELECT stats_reset FROM pg_stat_database WHERE datname = current_database()) AS statistics_since,
    pg_get_indexdef(s.indexrelid) AS definition
FROM pg_stat_user_indexes s
JOIN pg_index i ON i.indexrelid = s.indexrelid
WHERE s.schemaname = :'_schema'
  AND s.idx_scan = 0
  AND NOT i.indisunique
  AND NOT i.indisprimary
ORDER BY pg_relation_size(s.indexrelid) DESC, s.relname, s.indexrelname;
