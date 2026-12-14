-- Where a GUID appears: every uuid column of every table that holds it, with the number of rows. It reads every
-- uuid column, so it can be slow on a big database. Use it to answer "what is this id?".
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   guid    the GUID to look for (required)
--   schema  the schema to look at (default public)
--
-- Example:
--   psql "$FARGO_DB" -v guid=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/database/find-guid.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema,
       concat_ws(' ', CASE WHEN :{?guid} THEN NULL ELSE 'Set the GUID: \set guid <guid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?guid} \\
SELECT table_name, column_name, matches
FROM (
    SELECT
        c.table_name,
        c.column_name,
        (xpath(
            '/row/n/text()',
            query_to_xml(
                format('SELECT count(*) AS n FROM %I.%I WHERE %I = %L::uuid',
                       c.table_schema, c.table_name, c.column_name, :'guid'),
                false, true, '')))[1]::text::bigint AS matches
    FROM information_schema.columns c
    JOIN information_schema.tables t
      ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
    WHERE c.table_schema = :'_schema'
      AND c.data_type = 'uuid'
) found
WHERE matches > 0
ORDER BY table_name, column_name;
\endif
