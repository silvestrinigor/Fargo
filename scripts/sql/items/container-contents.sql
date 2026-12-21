-- The items directly inside one container, with their articles. Use container-tree.sql to include what is
-- inside those items too. "inside_lost_container" is true when the item sits inside a lost container (this one
-- or one above it), so it does not count as stock even if its own status is active.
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
WITH RECURSIVE lost_subtree AS (
    SELECT child.guid
    FROM items child
    JOIN items lost ON lost.guid = child.parent_item_container_guid
    WHERE lost.status = (SELECT id FROM item_status_types WHERE name = 'Lost')
    UNION ALL
    SELECT descendant.guid
    FROM items descendant
    JOIN lost_subtree ancestor ON descendant.parent_item_container_guid = ancestor.guid
)
SELECT
    arte.name AS article,
    atype.name AS article_type,
    i.guid AS item_guid,
    s.name AS status,
    i.guid IN (SELECT guid FROM lost_subtree) AS inside_lost_container,
    i.expires_at
FROM items i
JOIN articles art ON art.guid = i.article_guid
JOIN entities arte ON arte.guid = art.guid
JOIN article_types atype ON atype.id = art.article_type
JOIN item_status_types s ON s.id = i.status
WHERE i.parent_item_container_guid = :'container'::uuid
ORDER BY arte.name, i.guid;
\endif
