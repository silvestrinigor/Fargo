-- Every table with its estimated row count and its size, biggest first. The row count is an estimate from the
-- last analyze; row-counts.sql counts exactly.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   schema  the schema to look at (default public)
--   limit   rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -v limit=20 -f scripts/sql/database/tables.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
\set _limit :limit \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    c.relname AS table_name,
    CASE WHEN c.reltuples < 0 THEN NULL ELSE c.reltuples::bigint END AS estimated_rows,
    pg_size_pretty(pg_total_relation_size(c.oid)) AS total_size,
    pg_size_pretty(pg_relation_size(c.oid))       AS table_size,
    pg_size_pretty(pg_indexes_size(c.oid))        AS index_size
FROM pg_class c
JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = :'_schema'
  AND c.relkind IN ('r', 'p')
ORDER BY pg_total_relation_size(c.oid) DESC, c.relname
LIMIT :_limit;
