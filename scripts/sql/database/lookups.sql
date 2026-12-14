-- The values of every reference table, the ones that mirror an enum and have just an id and a name. It shows what
-- a number stored in another table means.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   schema  the schema to look at (default public)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/database/lookups.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema \gset \\

WITH lookups AS (
    SELECT c.table_name
    FROM information_schema.columns c
    JOIN information_schema.tables t
      ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
    WHERE c.table_schema = :'_schema'
    GROUP BY c.table_name
    HAVING array_agg(c.column_name::text ORDER BY c.column_name::text) = ARRAY['id', 'name']
)
SELECT l.table_name, x.id, x.name
FROM lookups l
CROSS JOIN LATERAL xmltable(
    '/table/row'
    PASSING query_to_xml(format('SELECT id::int AS id, name FROM %I.%I', :'_schema', l.table_name), false, false, '')
    COLUMNS id int PATH 'id', name text PATH 'name') x
ORDER BY l.table_name, x.id;
