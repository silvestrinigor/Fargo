-- Login attempts, newest first, successful and failed.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   identifier  only this identifier, the nameid that was typed (default: all)
--   ip          only this address (default: all)
--   failed      true to show only failed attempts (default: all)
--   days        how far back to look (default 7)
--   limit       rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -v failed=true -v days=1 -f scripts/sql/auth/login-attempts.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _identifier :identifier \\
\set _ip :ip \\
\set _failed :failed \\
\set _days :days \\
\set _limit :limit \\
SELECT CASE WHEN :{?identifier} THEN :'_identifier' ELSE '' END AS _identifier,
       CASE WHEN :{?ip} THEN :'_ip' ELSE '' END AS _ip,
       CASE WHEN :{?failed} THEN :'_failed' ELSE '' END AS _failed,
       CASE WHEN :{?days} THEN :'_days' ELSE '7' END AS _days,
       CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    t.occurred_at,
    t.actor_identifier AS identifier,
    t.ip_address,
    t.successful
FROM authentication_attempt t
WHERE t.occurred_at >= now() - make_interval(days => :_days)
  AND (:'_identifier' = '' OR t.actor_identifier = :'_identifier')
  AND (:'_ip' = '' OR t.ip_address = :'_ip')
  AND (:'_failed' <> 'true' OR NOT t.successful)
ORDER BY t.occurred_at DESC, t.guid
LIMIT :_limit;
