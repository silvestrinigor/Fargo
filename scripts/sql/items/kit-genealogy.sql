-- What a kit item was built from: the component items consumed into it, and the kit items consumed into those, at
-- any depth. A component keeps the status Consumed while it lives inside its kit item. A kit item that was received
-- as a finished kit has no consumed components, so this lists nothing for it.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   item  the GUID of the kit item (required)
--
-- Example:
--   psql "$FARGO_DB" -v item=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/items/kit-genealogy.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?item} THEN NULL ELSE 'Set the item: \set item <kit item guid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?item} \\
WITH RECURSIVE built_from AS (
    SELECT child.guid, child.article_guid, child.parent_item_container_guid AS kit_guid, 1 AS depth
    FROM items child
    WHERE child.parent_item_container_guid = :'item'::uuid
      AND child.status = (SELECT id FROM item_status_types WHERE name = 'Consumed')
    UNION ALL
    SELECT child.guid, child.article_guid, child.parent_item_container_guid, parent.depth + 1
    FROM items child
    JOIN built_from parent ON child.parent_item_container_guid = parent.guid
    WHERE child.status = (SELECT id FROM item_status_types WHERE name = 'Consumed')
)
SELECT
    b.depth,
    art.name AS article,
    b.guid AS component_item_guid,
    b.kit_guid AS inside_kit_item,
    i.expires_at
FROM built_from b
JOIN items i ON i.guid = b.guid
JOIN articles art ON art.guid = b.article_guid
ORDER BY b.depth, art.name, b.guid;
\endif
