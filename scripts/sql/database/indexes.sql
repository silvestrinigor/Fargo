-- The indexes of every table, or of one table, with their size and how often they were used.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   table   only this table (default: all tables)
--   schema  the schema to look at (default public)
--
-- Example:
--   psql "$FARGO_DB" -v table=audit_logs -f scripts/sql/database/indexes.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _table :table \\
\set _schema :schema \\
SELECT CASE WHEN :{?table} THEN :'_table' ELSE '' END AS _table,
       CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema \gset \\

SELECT
    s.relname      AS table_name,
    s.indexrelname AS index_name,
    i.indisunique  AS is_unique,
    pg_size_pretty(pg_relation_size(s.indexrelid)) AS size,
    s.idx_scan     AS scans,
    pg_get_indexdef(s.indexrelid) AS definition
FROM pg_stat_user_indexes s
JOIN pg_index i ON i.indexrelid = s.indexrelid
WHERE s.schemaname = :'_schema'
  AND (:'_table' = '' OR s.relname = :'_table')
ORDER BY s.relname, s.indexrelname;
