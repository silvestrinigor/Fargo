-- Where one item has been, in order: each container it was in and for how long. An open end means it is
-- still there.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   item  the GUID of the item (required)
--
-- Example:
--   psql "$FARGO_DB" -v item=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/items/location-history.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?item} THEN NULL ELSE 'Set the item: \set item <item guid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?item} \\
SELECT
    lower(h.valid_period) AS from_time,
    upper(h.valid_period) AS to_time,
    h.parent_item_container_guid AS container_guid,
    carticle.name AS container_article,
    h.removed_from_containers
FROM item_parent_container_history h
LEFT JOIN items c ON c.guid = h.parent_item_container_guid
LEFT JOIN articles carticle ON carticle.guid = c.article_guid
WHERE h.item_guid = :'item'::uuid
ORDER BY lower(h.valid_period), h.id;
\endif
