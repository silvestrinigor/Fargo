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
    SELECT p.guid, p.name, p.description, 0 AS depth, ARRAY[p.name::text] AS path
    FROM partitions p
    WHERE p.parent_partition_guid IS NULL
    UNION ALL
    SELECT c.guid, c.name, c.description, t.depth + 1, t.path || c.name::text
    FROM partitions c
    JOIN tree t ON c.parent_partition_guid = t.guid
    WHERE t.depth < :_depth
)
SELECT
    repeat('    ', t.depth) || t.name AS partition,
    (SELECT count(*) FROM article_partitions x      WHERE x.partition_guid = t.guid) AS articles,
    (SELECT count(*) FROM item_partitions x         WHERE x.partition_guid = t.guid) AS items,
    (SELECT count(*) FROM supply_order_partitions x WHERE x.partition_guid = t.guid) AS supply_orders,
    t.description,
    t.guid
FROM tree t
ORDER BY t.path;
