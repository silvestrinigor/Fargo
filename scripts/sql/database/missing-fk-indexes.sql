-- Foreign keys with no index that starts with the key's columns. Without one, deleting a row of the referenced
-- table scans the whole referencing table.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   schema  the schema to look at (default public)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/database/missing-fk-indexes.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _schema :schema \\
SELECT CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema \gset \\

SELECT
    con.conrelid::regclass AS table_name,
    con.conname            AS constraint_name,
    pg_get_constraintdef(con.oid) AS definition
FROM pg_constraint con
JOIN pg_namespace n ON n.oid = con.connamespace
WHERE con.contype = 'f'
  AND n.nspname = :'_schema'
  AND NOT EXISTS (
      SELECT 1
      FROM pg_index i
      WHERE i.indrelid = con.conrelid
        AND i.indisvalid
        AND (string_to_array(i.indkey::text, ' ')::int2[])[1:cardinality(con.conkey)] @> con.conkey
        AND (string_to_array(i.indkey::text, ' ')::int2[])[1:cardinality(con.conkey)] <@ con.conkey)
ORDER BY con.conrelid::regclass::text, con.conname;
