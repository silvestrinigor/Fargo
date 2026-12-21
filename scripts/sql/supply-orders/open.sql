-- Supply orders that are not finished (not received, closed or cancelled), with how much of each was received.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   limit  rows to show (default 100)
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/supply-orders/open.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

\set _limit :limit \\
SELECT CASE WHEN :{?limit} THEN :'_limit' ELSE '100' END AS _limit \gset \\

SELECT
    oe.name AS reference,
    s.name AS status,
    o.created_at,
    o.placed_at,
    totals.lines,
    totals.ordered,
    totals.received,
    o.guid
FROM supply_orders o
JOIN entities oe ON oe.guid = o.guid
JOIN supply_order_statuses s ON s.id = o.status
CROSS JOIN LATERAL (
    SELECT count(*) AS lines,
           COALESCE(sum(l.ordered_quantity), 0)  AS ordered,
           COALESCE(sum(l.received_quantity), 0) AS received
    FROM supply_order_lines l
    WHERE l.supply_order_guid = o.guid
) totals
WHERE s.name NOT IN ('Received', 'Closed', 'Cancelled')
ORDER BY o.created_at DESC, o.guid
LIMIT :_limit;
