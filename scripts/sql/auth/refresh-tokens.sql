-- The refresh tokens of each user: how many are active, expired or revoked. A user with many active tokens
-- is signed in on many devices, or never signs out.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/auth/refresh-tokens.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    a.nameid,
    count(*) FILTER (WHERE r.revoked_at IS NULL AND r.expires_at > now()) AS active,
    count(*) FILTER (WHERE r.revoked_at IS NULL AND r.expires_at <= now()) AS expired,
    count(*) FILTER (WHERE r.revoked_at IS NOT NULL) AS revoked,
    max(r.expires_at) AS latest_expiry
FROM refresh_tokens r
JOIN actors a ON a.guid = r.user_guid
GROUP BY a.nameid
ORDER BY active DESC, a.nameid
LIMIT :_limit;
