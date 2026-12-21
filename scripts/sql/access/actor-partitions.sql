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
    FROM entity_partitions ap JOIN entities a ON a.guid = ap.entity_guid
    WHERE a.name = :'actor'

    UNION ALL
    SELECT aa.partition_guid, 'access', 'direct'
    FROM actor_partition_accesses aa JOIN entities a ON a.guid = aa.actor_guid
    WHERE a.name = :'actor'

    UNION ALL
    SELECT gp.partition_guid, 'member', 'group ' || g.name
    FROM user_user_groups m
    JOIN entities a ON a.guid = m.user_guid
    JOIN entities g ON g.guid = m.user_group_guid
    JOIN entity_partitions gp ON gp.entity_guid = g.guid
    WHERE a.name = :'actor'

    UNION ALL
    SELECT ga.partition_guid, 'access', 'group ' || g.name
    FROM user_user_groups m
    JOIN entities a ON a.guid = m.user_guid
    JOIN entities g ON g.guid = m.user_group_guid
    JOIN user_group_partition_accesses ga ON ga.user_group_guid = g.guid
    WHERE a.name = :'actor'
) x
JOIN entities p ON p.guid = x.partition_guid
ORDER BY p.name, x.relation, x.source;
\endif
