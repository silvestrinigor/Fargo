-- How many entries each actor wrote per day, newest day first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   days   how far back to look (default 30)
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v days=14 -f scripts/sql/audit-logs/activity-per-day.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    date_trunc('day', al.occurred_at)::date AS day,
    a.nameid                                AS actor,
    count(*)                                AS entries,
    count(*) FILTER (WHERE al.is_llm_request) AS llm_entries
FROM audit_logs al
JOIN actors a ON a.guid = al.actor_guid
WHERE al.occurred_at >= now() - make_interval(days => :_days)
GROUP BY 1, 2
ORDER BY day DESC, entries DESC, actor
LIMIT :_limit;
