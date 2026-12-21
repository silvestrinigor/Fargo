-- The permissions of an actor, and where each one comes from: given directly, or through a group the actor is
-- a member of. Only the groups the actor belongs to are read; a group's parent groups are not followed here.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   actor  the nameid of the user or service account (required)
--
-- Example:
--   psql "$FARGO_DB" -v actor=maria -f scripts/sql/access/user-permissions.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?actor} THEN NULL ELSE 'Set the actor: \set actor <nameid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?actor} \\
SELECT permission, source
FROM (
    SELECT act.name AS permission, 'direct' AS source
    FROM actor_permissions ap
    JOIN entities a ON a.guid = ap.actor_guid
    JOIN action_types act ON act.id = ap.action_type
    WHERE a.name = :'actor'

    UNION ALL
    SELECT act.name, 'group ' || ge.name
    FROM user_user_groups m
    JOIN entities a ON a.guid = m.user_guid
    JOIN user_groups g ON g.guid = m.user_group_guid
    JOIN entities ge ON ge.guid = g.guid
    JOIN user_group_permissions gp ON gp.user_group_guid = g.guid
    JOIN action_types act ON act.id = gp.action_type
    WHERE a.name = :'actor'
      AND g.is_active
) permissions
ORDER BY permission, source;
\endif
