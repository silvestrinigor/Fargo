-- User events (created, changed, permissions, groups, password and so on) and the fields each one changed,
-- newest first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   user   only this user, by nameid (default: all users)
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v user=maria -f scripts/sql/events/user-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _user :user \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?user} THEN :'_user' ELSE '' END AS _user,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    e.occurred_at,
    t.name AS event,
    u.nameid AS user_nameid,
    array_to_string(ue.changed_fields, ', ') AS changed_fields,
    COALESCE(a.nameid, e.actor_guid::text) AS actor
FROM user_events ue
JOIN events e ON e.guid = ue.guid
JOIN user_event_types t ON t.id = ue.user_event_type
JOIN actors u ON u.guid = ue.user_guid
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_user' = '' OR u.nameid = :'_user')
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
