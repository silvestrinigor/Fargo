-- The calculated load of each container: mass and volume of what is directly inside, the capacity band last
-- reported, and whether a recalculation is waiting. Fullest band first. "status" is the container's own status
-- and "inside_lost_container" is true when the container sits inside a lost container, so its load does not
-- count towards the containers above it. mass_grams and volume_mm3 are the active stock directly inside; the lost_*
-- columns are the lost items and lost event-tracked stock directly inside, which take no capacity.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/items/container-metrics.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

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
    art.name AS container_article,
    m.container_guid,
    st.name AS status,
    m.container_guid IN (SELECT guid FROM lost_subtree) AS inside_lost_container,
    b.name AS band,
    m.direct_contained_mass_in_grams AS mass_grams,
    m.direct_contained_volume_in_cubic_millimeters AS volume_mm3,
    m.direct_lost_mass_in_grams AS lost_mass_grams,
    m.direct_lost_volume_in_cubic_millimeters AS lost_volume_mm3,
    m.unknown_mass_count,
    m.unknown_volume_count,
    m.calculated_at,
    d.container_guid IS NOT NULL AS recalculation_pending
FROM item_container_metrics m
JOIN items i ON i.guid = m.container_guid
JOIN articles art ON art.guid = i.article_guid
JOIN item_status_types st ON st.id = i.status
JOIN capacity_bands b ON b.id = m.last_reported_band
LEFT JOIN item_container_metrics_dirty d ON d.container_guid = m.container_guid
ORDER BY m.last_reported_band DESC, m.calculated_at, m.container_guid
LIMIT :_limit;
