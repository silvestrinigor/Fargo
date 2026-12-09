-- A container and everything inside it, nested containers included, as an indented tree.
-- "inside_lost_container" is true for a node that sits inside a lost container somewhere above it, so it does
-- not count as stock even if its own status is active.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   container  the GUID of the top container item (required)
--   depth      how many levels to follow (default 10)
--
-- Example:
--   psql "$FARGO_DB" -v container=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/items/container-tree.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _depth :depth \\
SELECT CASE WHEN :{?depth} THEN :'_depth' ELSE '10' END AS _depth,
       concat_ws(' ', CASE WHEN :{?container} THEN NULL ELSE 'Set the container: \set container <item guid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?container} \\
WITH RECURSIVE lost_subtree AS (
    SELECT child.guid
    FROM items child
    JOIN items lost ON lost.guid = child.parent_item_container_guid
    WHERE lost.status = (SELECT id FROM item_status_types WHERE name = 'Lost')
    UNION ALL
    SELECT descendant.guid
    FROM items descendant
    JOIN lost_subtree ancestor ON descendant.parent_item_container_guid = ancestor.guid
),
tree AS (
    SELECT i.guid, i.article_guid, i.status, 0 AS depth, ARRAY[i.guid] AS path
    FROM items i
    WHERE i.guid = :'container'::uuid
    UNION ALL
    SELECT c.guid, c.article_guid, c.status, t.depth + 1, t.path || c.guid
    FROM items c
    JOIN tree t ON c.parent_item_container_guid = t.guid
    WHERE t.depth < :_depth
)
SELECT
    repeat('    ', t.depth) || art.name AS item,
    s.name AS status,
    t.guid IN (SELECT guid FROM lost_subtree) AS inside_lost_container,
    t.guid AS item_guid
FROM tree t
JOIN articles art ON art.guid = t.article_guid
JOIN item_status_types s ON s.id = t.status
ORDER BY t.path;
\endif
