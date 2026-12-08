-- The items directly inside one container, with their articles. Use container-tree.sql to include what is
-- inside those items too.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   container  the GUID of the container item (required)
--
-- Example:
--   psql "$FARGO_DB" -v container=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/items/container-contents.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?container} THEN NULL ELSE 'Set the container: \set container <item guid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?container} \\
SELECT
    art.name AS article,
    atype.name AS article_type,
    i.guid AS item_guid,
    s.name AS status,
    i.expires_at
FROM items i
JOIN articles art ON art.guid = i.article_guid
JOIN article_types atype ON atype.id = art.article_type
JOIN item_status_types s ON s.id = i.status
WHERE i.parent_item_container_guid = :'container'::uuid
ORDER BY art.name, i.guid;
\endif
