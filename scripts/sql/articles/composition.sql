-- How an article is made or used: the articles it is built from (kit components, pack contents, the article a
-- variation comes from) and the articles built from it. The article is matched by GUID, external id or part of
-- its name.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   article  GUID, external id, or part of the name (required)
--
-- Example:
--   psql "$FARGO_DB" -v article=Starter -f scripts/sql/articles/composition.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?article} THEN NULL ELSE 'Set the article: \set article <guid, external id or name>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?article} \\
WITH target AS (
    SELECT a.guid FROM articles a
    JOIN entities e ON e.guid = a.guid
    WHERE a.guid::text = :'article' OR a.external_id = :'article' OR e.name ILIKE '%' || :'article' || '%'
), links AS (
    SELECT 'kit' AS relation, kit_article_guid AS article_guid, from_article_guid, quantity
    FROM article_kit_components
    UNION ALL
    SELECT 'pack', pack_article_guid, from_article_guid, quantity
    FROM article_packs
    UNION ALL
    SELECT 'variation', variation_article_guid, from_article_guid, NULL::double precision
    FROM article_variations
)
SELECT
    l.relation,
    a.name AS article,
    f.name AS made_from,
    l.quantity
FROM links l
JOIN entities a ON a.guid = l.article_guid
JOIN entities f ON f.guid = l.from_article_guid
WHERE l.article_guid IN (SELECT guid FROM target)
   OR l.from_article_guid IN (SELECT guid FROM target)
ORDER BY l.relation, a.name, f.name;
\endif
