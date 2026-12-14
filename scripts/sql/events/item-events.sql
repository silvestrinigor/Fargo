-- Item events: created, moved, lost, found, expired, partitions changed, capacity changed. Newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   item   only the events of this item GUID (default: all items)
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v item=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/events/item-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _item :item \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?item} THEN :'_item' ELSE '' END AS _item,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    e.occurred_at,
    t.name AS event,
    art.name AS article,
    ie.item_guid,
    ie.from_item_container_guid AS from_container,
    ie.to_item_container_guid   AS to_container,
    CASE WHEN ie.previous_band IS NOT NULL OR ie.new_band IS NOT NULL
         THEN concat(pb.name, ' -> ', nb.name) END AS capacity_band,
    COALESCE(a.nameid, e.actor_guid::text) AS actor
FROM item_events ie
JOIN events e ON e.guid = ie.guid
JOIN item_event_types t ON t.id = ie.item_event_type
JOIN items i ON i.guid = ie.item_guid
JOIN articles art ON art.guid = i.article_guid
LEFT JOIN capacity_bands pb ON pb.id = ie.previous_band
LEFT JOIN capacity_bands nb ON nb.id = ie.new_band
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_item' = '' OR ie.item_guid = NULLIF(:'_item', '')::uuid)
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
