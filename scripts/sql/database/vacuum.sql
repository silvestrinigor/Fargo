-- Dead rows and the last vacuum and analyze of each table, most dead rows first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   schema  the schema to look at (default public)
--   limit   rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/database/vacuum.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
\set _limit :limit \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    relname AS table_name,
    n_live_tup AS live_rows,
    n_dead_tup AS dead_rows,
    round(100.0 * n_dead_tup / NULLIF(n_live_tup + n_dead_tup, 0), 1) AS dead_percent,
    last_vacuum,
    last_autovacuum,
    last_analyze,
    last_autoanalyze
FROM pg_stat_user_tables
WHERE schemaname = :'_schema'
ORDER BY n_dead_tup DESC, relname
LIMIT :_limit;
