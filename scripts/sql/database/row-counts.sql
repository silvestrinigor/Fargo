-- The exact number of rows in every table, biggest first. It reads every table, so it can be slow on a big
-- database; tables.sql gives estimates instantly.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   schema  the schema to look at (default public)
--   min     only tables with at least this many rows (default 0)
--
-- Example:
--   psql "$FARGO_DB" -v min=1 -f scripts/sql/database/row-counts.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
\set _min :min \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema,
       CASE WHEN :{?min} THEN :'_min' ELSE '0' END AS _min \gset \\

SELECT table_name, row_count
FROM (
    SELECT
        t.table_name,
        (xpath(
            '/row/n/text()',
            query_to_xml(
                format('SELECT count(*) AS n FROM %I.%I', t.table_schema, t.table_name),
                false, true, '')))[1]::text::bigint AS row_count
    FROM information_schema.tables t
    WHERE t.table_schema = :'_schema'
      AND t.table_type = 'BASE TABLE'
) counts
WHERE row_count >= :_min
ORDER BY row_count DESC, table_name;
