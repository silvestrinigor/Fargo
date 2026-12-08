-- User group events and the fields each one changed, newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   user_group  only this group, by nameid (default: all groups)
--   days        how far back to look (default 30)
--   limit       rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v user_group=warehouse -f scripts/sql/events/user-group-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _user_group :user_group \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?user_group} THEN :'_user_group' ELSE '' END AS _user_group,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    e.occurred_at,
    t.name AS event,
    g.nameid AS user_group,
    array_to_string(ge.changed_fields, ', ') AS changed_fields,
    COALESCE(a.nameid, e.actor_guid::text) AS actor
FROM user_group_events ge
JOIN events e ON e.guid = ge.guid
JOIN user_group_event_types t ON t.id = ge.user_group_event_type
JOIN user_groups g ON g.guid = ge.user_group_guid
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_user_group' = '' OR g.nameid = :'_user_group')
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
