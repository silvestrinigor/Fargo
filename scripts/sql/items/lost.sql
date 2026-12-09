-- Items currently marked lost, with their current container, the container they were lost from
-- (read from the latest Lost event, since a lost item keeps its container), and when they were reported lost.
-- Longest lost first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/items/lost.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    i.guid AS item_guid,
    art.name AS article,
    i.parent_item_container_guid AS container,
    last_lost.from_item_container_guid AS lost_from_container,
    last_lost.occurred_at AS lost_at
FROM items i
JOIN item_status_types s ON s.id = i.status
JOIN articles art ON art.guid = i.article_guid
LEFT JOIN LATERAL (
    SELECT ie.from_item_container_guid, e.occurred_at
    FROM item_events ie
    JOIN events e ON e.guid = ie.guid
    JOIN item_event_types t ON t.id = ie.item_event_type
    WHERE ie.item_guid = i.guid AND t.name = 'Lost'
    ORDER BY e.occurred_at DESC
    LIMIT 1
) last_lost ON true
WHERE s.name = 'Lost'
ORDER BY lost_at NULLS LAST, i.guid
LIMIT :_limit;
