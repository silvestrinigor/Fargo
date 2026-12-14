-- The partitions an actor belongs to and can access, and where each comes from: given directly, or through a
-- group the actor is a member of.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   actor  the nameid of the user or service account (required)
--
-- Example:
--   psql "$FARGO_DB" -v actor=maria -f scripts/sql/access/actor-partitions.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?actor} THEN NULL ELSE 'Set the actor: \set actor <nameid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?actor} \\
SELECT p.name AS partition, x.relation, x.source, p.guid AS partition_guid
FROM (
    SELECT ap.partition_guid, 'member' AS relation, 'direct' AS source
    FROM actor_partitions ap JOIN actors a ON a.guid = ap.actor_guid
    WHERE a.nameid = :'actor'

    UNION ALL
    SELECT aa.partition_guid, 'access', 'direct'
    FROM actor_partition_accesses aa JOIN actors a ON a.guid = aa.actor_guid
    WHERE a.nameid = :'actor'

    UNION ALL
    SELECT gp.partition_guid, 'member', 'group ' || g.nameid
    FROM user_user_groups m
    JOIN actors a ON a.guid = m.user_guid
    JOIN user_groups g ON g.guid = m.user_group_guid
    JOIN user_group_partitions gp ON gp.user_group_guid = g.guid
    WHERE a.nameid = :'actor'

    UNION ALL
    SELECT ga.partition_guid, 'access', 'group ' || g.nameid
    FROM user_user_groups m
    JOIN actors a ON a.guid = m.user_guid
    JOIN user_groups g ON g.guid = m.user_group_guid
    JOIN user_group_partition_accesses ga ON ga.user_group_guid = g.guid
    WHERE a.nameid = :'actor'
) x
JOIN partitions p ON p.guid = x.partition_guid
ORDER BY p.name, x.relation, x.source;
\endif
