-- How many events of each kind happened per day, newest day first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   days   how far back to look (default 30)
--
-- Example:
--   psql "$FARGO_DB" -v days=14 -f scripts/sql/events/counts-per-day.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _days :days \\
SELECT CASE WHEN :{?days} THEN :'_days' ELSE '30' END AS _days \gset \\

SELECT
    date_trunc('day', e.occurred_at)::date AS day,
    et.name AS kind,
    count(*) AS events
FROM events e
JOIN event_types et ON et.id = e.event_type
WHERE e.occurred_at >= now() - make_interval(days => :_days)
GROUP BY 1, 2
ORDER BY day DESC, kind;
