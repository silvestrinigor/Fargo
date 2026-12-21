-- Variations, packs and kits whose tracking mode differs from the article they are built from. A kit is listed once
-- per component with a different mode. Newer rules take the mode from the source, so these articles predate the rule
-- and cannot be assembled or disassembled until their mode matches.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/articles/tracking-mode-mismatches.sql

WITH links AS (
    SELECT 'variation' AS relation, variation_article_guid AS article_guid, from_article_guid
    FROM article_variations
    UNION ALL
    SELECT 'pack', pack_article_guid, from_article_guid
    FROM article_packs
    UNION ALL
    SELECT 'kit', kit_article_guid, from_article_guid
    FROM article_kit_components
)
SELECT
    l.relation,
    ae.name      AS article,
    am.name      AS article_mode,
    fe.name      AS source,
    fm.name      AS source_mode,
    l.article_guid
FROM links l
JOIN articles a  ON a.guid = l.article_guid
JOIN articles f  ON f.guid = l.from_article_guid
JOIN entities ae ON ae.guid = a.guid
JOIN entities fe ON fe.guid = f.guid
JOIN article_tracking_modes am ON am.id = a.tracking_mode
JOIN article_tracking_modes fm ON fm.id = f.tracking_mode
WHERE a.tracking_mode <> f.tracking_mode
ORDER BY l.relation, ae.name, fe.name;
