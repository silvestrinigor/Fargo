-- Articles with their type, tracking mode and how many items each has, by name.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   article_type  only this type: Default, Variation, Pack, Kit or Container (default: all)
--   search        part of the name or the external id (default: all)
--   limit         rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v article_type=Container -f scripts/sql/articles/list.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _article_type :article_type \\
\set _search :search \\
\set _limit :limit \\
SELECT CASE WHEN :{?article_type} THEN :'_article_type' ELSE '' END AS _article_type,
       CASE WHEN :{?search} THEN :'_search' ELSE '' END AS _search,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    arte.name,
    art.external_id,
    atype.name AS article_type,
    mode.name AS tracking_mode,
    art.is_active,
    (SELECT count(*) FROM items i WHERE i.article_guid = art.guid) AS items,
    art.guid
FROM articles art
JOIN entities arte ON arte.guid = art.guid
JOIN article_types atype ON atype.id = art.article_type
JOIN article_tracking_modes mode ON mode.id = art.tracking_mode
WHERE (:'_article_type' = '' OR atype.name = :'_article_type')
  AND (:'_search' = '' OR arte.name ILIKE '%' || :'_search' || '%' OR art.external_id ILIKE '%' || :'_search' || '%')
ORDER BY arte.name, art.guid
LIMIT :_limit;
