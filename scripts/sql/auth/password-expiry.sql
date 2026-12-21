-- Users who must change their password, or whose password expires, soonest first. A user with no date has no
-- password expiry set.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 200)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/auth/password-expiry.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '200' END AS _limit \gset \\

SELECT
    ae.name AS nameid,
    a.is_active,
    ua.require_password_change_at,
    ua.require_password_change_at <= now() AS change_required_now,
    ua.default_password_expiration_period
FROM user_authentications ua
JOIN actors a ON a.guid = ua.user_guid
JOIN entities ae ON ae.guid = a.guid
WHERE ua.require_password_change_at IS NOT NULL
ORDER BY ua.require_password_change_at, ae.name
LIMIT :_limit;
