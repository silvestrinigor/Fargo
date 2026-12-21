-- The partitions as a tree, with how many articles, items and supply orders sit directly in each.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   depth  how many levels to follow (default 20)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/access/partitions-tree.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _depth :depth \\
SELECT CASE WHEN :{?depth} THEN :'_depth' ELSE '20' END AS _depth \gset \\

WITH RECURSIVE tree AS (
    SELECT p.guid, e.name, e.description, 0 AS depth, ARRAY[e.name::text] AS path
    FROM partitions p
    JOIN entities e ON e.guid = p.guid
    WHERE p.parent_partition_guid IS NULL
    UNION ALL
    SELECT c.guid, ec.name, ec.description, t.depth + 1, t.path || ec.name::text
    FROM partitions c
    JOIN entities ec ON ec.guid = c.guid
    JOIN tree t ON c.parent_partition_guid = t.guid
    WHERE t.depth < :_depth
)
SELECT
    repeat('    ', t.depth) || t.name AS partition,
    (SELECT count(*) FROM entity_partitions x JOIN entities xe ON xe.guid = x.entity_guid WHERE x.partition_guid = t.guid AND xe.entity_type = 0) AS articles,
    (SELECT count(*) FROM entity_partitions x JOIN entities xe ON xe.guid = x.entity_guid WHERE x.partition_guid = t.guid AND xe.entity_type = 1) AS items,
    (SELECT count(*) FROM entity_partitions x JOIN entities xe ON xe.guid = x.entity_guid WHERE x.partition_guid = t.guid AND xe.entity_type = 5) AS supply_orders,
    t.description,
    t.guid
FROM tree t
ORDER BY t.path;
