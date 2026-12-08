-- Service account events (created, secret rotated, permissions, ...) and the fields each one changed, newest
-- first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   service_account  only this service account, by nameid (default: all)
--   days             how far back to look (default 30)
--   limit            rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v service_account=erp -f scripts/sql/events/service-account-events.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _service_account :service_account \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?service_account} THEN :'_service_account' ELSE '' END AS _service_account,
       CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    e.occurred_at,
    t.name AS event,
    s.nameid AS service_account,
    array_to_string(se.changed_fields, ', ') AS changed_fields,
    COALESCE(a.nameid, e.actor_guid::text) AS actor
FROM service_account_events se
JOIN events e ON e.guid = se.guid
JOIN service_account_event_types t ON t.id = se.service_account_event_type
JOIN actors s ON s.guid = se.service_account_guid
LEFT JOIN actors a ON a.guid = e.actor_guid
WHERE e.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_service_account' = '' OR s.nameid = :'_service_account')
ORDER BY e.occurred_at DESC, e.guid
LIMIT :_limit;
