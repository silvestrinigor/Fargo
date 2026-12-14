-- Foreign keys, with what happens to the rows that point at a deleted row. With a table, it shows the keys
-- that table has and the keys other tables have to it, so you can see what a delete cascades to or is blocked by.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   table   only keys from or to this table (default: all tables)
--   schema  the schema to look at (default public)
--
-- Example:
--   psql "$FARGO_DB" -v table=items -f scripts/sql/database/foreign-keys.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _table :table \\
\set _schema :schema \\
SELECT CASE WHEN :{?table} THEN :'_table' ELSE '' END AS _table,
       CASE WHEN :{?schema} THEN :'_schema' ELSE 'public' END AS _schema \gset \\

SELECT
    con.conrelid::regclass  AS table_name,
    con.conname             AS constraint_name,
    con.confrelid::regclass AS references_table,
    CASE con.confdeltype
        WHEN 'a' THEN 'NO ACTION'
        WHEN 'r' THEN 'RESTRICT'
        WHEN 'c' THEN 'CASCADE'
        WHEN 'n' THEN 'SET NULL'
        WHEN 'd' THEN 'SET DEFAULT'
    END                     AS on_delete,
    pg_get_constraintdef(con.oid) AS definition
FROM pg_constraint con
JOIN pg_namespace n ON n.oid = con.connamespace
WHERE con.contype = 'f'
  AND n.nspname = :'_schema'
  AND (:'_table' = ''
       OR con.conrelid::regclass::text  = :'_table'
       OR con.confrelid::regclass::text = :'_table')
ORDER BY con.conrelid::regclass::text, con.conname;
