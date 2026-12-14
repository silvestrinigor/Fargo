-- The sessions of this database that are doing something, longest-running first.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   seconds  only sessions whose query has run at least this long (default 0)
--
-- Example:
--   psql "$FARGO_DB" -v seconds=5 -f scripts/sql/database/activity.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _seconds :seconds \\
SELECT CASE WHEN :{?seconds} THEN :'_seconds' ELSE '0' END AS _seconds \gset \\

SELECT
    pid,
    usename AS user_name,
    application_name,
    state,
    wait_event_type,
    wait_event,
    now() - xact_start  AS transaction_age,
    now() - query_start AS query_age,
    left(query, 200)    AS query
FROM pg_stat_activity
WHERE datname = current_database()
  AND pid <> pg_backend_pid()
  AND state <> 'idle'
  AND now() - query_start >= make_interval(secs => :_seconds)
ORDER BY query_start;
