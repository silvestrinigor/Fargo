-- The user groups as a tree, with their number of members and whether they are active.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   depth  how many levels to follow (default 10)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/access/user-groups.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _depth :depth \\
SELECT CASE WHEN :{?depth} THEN :'_depth' ELSE '10' END AS _depth \gset \\

WITH RECURSIVE tree AS (
    SELECT g.guid, g.nameid, g.is_active, g.description, 0 AS depth, ARRAY[g.nameid::text] AS path
    FROM user_groups g
    WHERE g.parent_user_group_guid IS NULL
    UNION ALL
    SELECT c.guid, c.nameid, c.is_active, c.description, t.depth + 1, t.path || c.nameid::text
    FROM user_groups c
    JOIN tree t ON c.parent_user_group_guid = t.guid
    WHERE t.depth < :_depth
)
SELECT
    repeat('    ', t.depth) || t.nameid AS user_group,
    t.is_active,
    (SELECT count(*) FROM user_user_groups m WHERE m.user_group_guid = t.guid) AS members,
    t.description
FROM tree t
ORDER BY t.path;
