-- Every actor (user or service account) with its type and whether it is active.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   actor_type  only User or Service (default: both)
--   active      only true or false (default: both)
--   search      part of the nameid (default: all)
--   limit       rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v actor_type=Service -f scripts/sql/access/actors.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _actor_type :actor_type \\
\set _active :active \\
\set _search :search \\
\set _limit :limit \\
SELECT CASE WHEN :{?actor_type} THEN :'_actor_type' ELSE '' END AS _actor_type,
       CASE WHEN :{?active} THEN :'_active' ELSE '' END AS _active,
       CASE WHEN :{?search} THEN :'_search' ELSE '' END AS _search,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    ae.name AS nameid,
    t.name AS actor_type,
    a.is_active,
    concat_ws(' ', u.first_name, u.last_name) AS full_name,
    ae.description,
    a.guid
FROM actors a
JOIN entities ae ON ae.guid = a.guid
JOIN actor_types t ON t.id = a.actor_type
LEFT JOIN users u ON u.actor_guid = a.guid
WHERE (:'_actor_type' = '' OR t.name = :'_actor_type')
  AND (:'_active' = '' OR a.is_active = NULLIF(:'_active', '')::boolean)
  AND (:'_search' = '' OR ae.name ILIKE '%' || :'_search' || '%')
ORDER BY ae.name
LIMIT :_limit;
