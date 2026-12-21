-- The members of a user group.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   user_group  the nameid of the group (required)
--
-- Example:
--   psql "$FARGO_DB" -v user_group=warehouse -f scripts/sql/access/group-members.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?user_group} THEN NULL ELSE 'Set the group: \set user_group <nameid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?user_group} \\
SELECT
    ae.name AS nameid,
    concat_ws(' ', u.first_name, u.last_name) AS full_name,
    a.is_active
FROM user_groups g
JOIN entities ge ON ge.guid = g.guid
JOIN user_user_groups m ON m.user_group_guid = g.guid
JOIN actors a ON a.guid = m.user_guid
JOIN entities ae ON ae.guid = a.guid
LEFT JOIN users u ON u.actor_guid = a.guid
WHERE ge.name = :'user_group'
ORDER BY ae.name;
\endif
