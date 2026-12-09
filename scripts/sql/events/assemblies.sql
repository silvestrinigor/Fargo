-- Assemblies and disassemblies of kits and packs, newest first: the article, the quantity, where the components
-- or the kit came from and went to, and how many stock events the operation wrote (event-tracked kits write one
-- Consumed event per component and a Produced event for the kit, or the reverse).
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   article  only this article GUID (default: all articles)
--   days     how far back to look (default 30)
--   limit    rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v article=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/events/assemblies.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _article :article \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?article} THEN :'_article' ELSE '' END AS _article,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    x.occurred_at,
    CASE x.direction WHEN 1 THEN 'Assemble' WHEN 2 THEN 'Disassemble' ELSE x.direction::text END AS direction,
    art.name AS article,
    x.quantity,
    x.source_container_guid AS from_container,
    x.destination_container_guid AS to_container,
    COALESCE(a.nameid, x.actor_guid::text) AS actor,
    (SELECT count(*) FROM article_item_events ev WHERE ev.operation_guid = x.guid) AS stock_events,
    x.guid AS assembly_guid
FROM assemblies x
JOIN articles art ON art.guid = x.article_guid
LEFT JOIN actors a ON a.guid = x.actor_guid
WHERE x.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_article' = '' OR x.article_guid = NULLIF(:'_article', '')::uuid)
ORDER BY x.occurred_at DESC, x.guid
LIMIT :_limit;
