-- The columns of one table, in order.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   table   the table name (required)
--   schema  the schema to look at (default public)
--
-- Example:
--   psql "$FARGO_DB" -v table=items -f scripts/sql/database/columns.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema,
       concat_ws(' ', CASE WHEN :{?table} THEN NULL ELSE 'Set the table: \set table <name>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?table} \\
SELECT
    c.ordinal_position AS pos,
    c.column_name,
    c.data_type,
    c.character_maximum_length AS max_length,
    c.is_nullable,
    c.column_default
FROM information_schema.columns c
WHERE c.table_schema = :'_schema'
  AND c.table_name = :'table'
ORDER BY c.ordinal_position;
\endif
