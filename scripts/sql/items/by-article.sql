-- The items of an article, with the container each one is in. The article is matched by GUID, external id or
-- part of its name.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   article  GUID, external id, or part of the name (required)
--   limit    rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v article=Rice -f scripts/sql/items/by-article.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit,
       concat_ws(' ', CASE WHEN :{?article} THEN NULL ELSE 'Set the article: \set article <guid, external id or name>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?article} \\
SELECT
    art.name AS article,
    i.guid AS item_guid,
    s.name AS status,
    i.parent_item_container_guid AS container_guid,
    carticle.name AS container_article,
    i.produced_at,
    i.expires_at
FROM items i
JOIN articles art ON art.guid = i.article_guid
JOIN item_status_types s ON s.id = i.status
LEFT JOIN items c ON c.guid = i.parent_item_container_guid
LEFT JOIN articles carticle ON carticle.guid = c.article_guid
WHERE art.guid::text = :'article'
   OR art.external_id = :'article'
   OR art.name ILIKE '%' || :'article' || '%'
ORDER BY art.name, i.produced_at NULLS LAST, i.guid
LIMIT :_limit;
\endif
