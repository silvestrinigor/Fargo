-- Container articles with their maximum mass and volume and how many article types they allow.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/articles/containers.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    art.name AS container_article,
    c.max_mass_value,
    c.max_mass_in_grams,
    c.max_volume_value,
    c.max_volume_in_cubic_millimeters,
    (SELECT count(*) FROM article_container_allowed_articles x WHERE x.container_article_guid = c.article_guid) AS allowed_articles,
    art.guid AS article_guid
FROM article_containers c
JOIN articles art ON art.guid = c.article_guid
ORDER BY art.name, art.guid
LIMIT :_limit;
