-- Identifiers and addresses with repeated failed logins, most failures first. Use it to spot guessing.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   hours  how far back to look (default 24)
--   min    only pairs with at least this many failures (default 3)
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -v hours=1 -v min=5 -f scripts/sql/auth/failed-logins.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _hours :hours \\
\set _min :min \\
\set _limit :limit \\
SELECT CASE WHEN :{?hours} THEN :'_hours' ELSE '24' END AS _hours,
       CASE WHEN :{?min} THEN :'_min' ELSE '3' END AS _min,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    t.actor_identifier AS identifier,
    t.ip_address,
    count(*) AS failures,
    min(t.occurred_at) AS first_failure,
    max(t.occurred_at) AS last_failure
FROM authentication_attempt t
WHERE NOT t.successful
  AND t.occurred_at >= now() - make_interval(hours => :_hours)
GROUP BY t.actor_identifier, t.ip_address
HAVING count(*) >= :_min
ORDER BY failures DESC, last_failure DESC
LIMIT :_limit;
