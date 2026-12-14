-- How many items each article has, split by status, biggest first.
--
-- "active" counts items that count as stock: active status and not inside a lost container. "lost" counts items
-- with their own lost status. "inside_lost_container" counts active-status items that sit inside a lost container,
-- so they do not count as stock; active + inside_lost_container is every active-status item.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/articles/items-per-article.sql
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
    art.name AS article,
    count(*) AS items,
    count(*) FILTER (WHERE s.name = 'Active' AND i.guid NOT IN (SELECT guid FROM lost_subtree)) AS active,
    count(*) FILTER (WHERE s.name = 'Lost')   AS lost,
    count(*) FILTER (WHERE s.name = 'Active' AND i.guid IN (SELECT guid FROM lost_subtree)) AS inside_lost_container,
    count(*) FILTER (WHERE i.expires_at < now()) AS expired
FROM items i
JOIN articles art ON art.guid = i.article_guid
JOIN item_status_types s ON s.id = i.status
GROUP BY art.guid, art.name
ORDER BY items DESC, art.name
LIMIT :_limit;
