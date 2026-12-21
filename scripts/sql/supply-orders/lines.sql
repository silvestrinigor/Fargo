-- The lines of one supply order with the quantity ordered and received. The order is matched by GUID or reference.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   supply_order  GUID or reference of the order (required)
--
-- Example:
--   psql "$FARGO_DB" -v supply_order=PO-1001 -f scripts/sql/supply-orders/lines.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?supply_order} THEN NULL ELSE 'Set the order: \set supply_order <guid or reference>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?supply_order} \\
SELECT
    oe.name AS reference,
    art.name AS article,
    l.ordered_quantity,
    l.received_quantity,
    l.ordered_quantity - l.received_quantity AS missing
FROM supply_orders o
JOIN entities oe ON oe.guid = o.guid
JOIN supply_order_lines l ON l.supply_order_guid = o.guid
JOIN entities art ON art.guid = l.article_guid
WHERE o.guid::text = :'supply_order' OR oe.name = :'supply_order'
ORDER BY art.name;
\endif
