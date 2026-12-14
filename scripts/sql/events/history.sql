-- Everything recorded about one entity, oldest first: item, article, user, user group, service account or
-- partition events, and stock movements that mention the item, article or container. Give any GUID; use
-- database/find-guid.sql first if you do not know what it is.
--
-- Variables (in psql: \set name value; from the shell: psql -v name=value):
--   guid   the GUID of the entity (required)
--
-- Example:
--   psql "$FARGO_DB" -v guid=6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c -f scripts/sql/events/history.sql
--
-- Paste the whole file into psql, or run it with \i <path>. Set the variables first with \set, one per line.

SELECT concat_ws(' ', CASE WHEN :{?guid} THEN NULL ELSE 'Set the GUID: \set guid <guid>' END) AS _missing \gset \\
\echo :_missing \\

\if :{?guid} \\
WITH target AS (SELECT :'guid'::uuid AS guid)
SELECT occurred_at, kind, event, details, actor, event_guid
FROM (
    SELECT e.occurred_at, 'Item' AS kind, t.name AS event,
           format('from %s to %s', COALESCE(ie.from_item_container_guid::text, '-'), COALESCE(ie.to_item_container_guid::text, '-')) AS details,
           COALESCE(a.nameid, e.actor_guid::text) AS actor, e.guid AS event_guid
    FROM item_events ie
    JOIN events e ON e.guid = ie.guid
    JOIN item_event_types t ON t.id = ie.item_event_type
    LEFT JOIN actors a ON a.guid = e.actor_guid
    WHERE ie.item_guid = (SELECT guid FROM target)

    UNION ALL
    SELECT e.occurred_at, 'Article', t.name, array_to_string(ae.changed_fields, ', '),
           COALESCE(a.nameid, e.actor_guid::text), e.guid
    FROM article_events ae
    JOIN events e ON e.guid = ae.guid
    JOIN article_event_types t ON t.id = ae.article_event_type
    LEFT JOIN actors a ON a.guid = e.actor_guid
    WHERE ae.article_guid = (SELECT guid FROM target)

    UNION ALL
    SELECT e.occurred_at, 'Stock', t.name,
           format('quantity %s, item %s, from %s to %s', x.quantity, COALESCE(x.item_guid::text, '-'),
                  COALESCE(x.from_item_container_guid::text, '-'), COALESCE(x.to_item_container_guid::text, '-')),
           COALESCE(a.nameid, e.actor_guid::text), e.guid
    FROM article_item_events x
    JOIN events e ON e.guid = x.guid
    JOIN article_item_event_types t ON t.id = x.article_item_event_type
    LEFT JOIN actors a ON a.guid = e.actor_guid
    WHERE x.article_guid = (SELECT guid FROM target)
       OR x.item_guid = (SELECT guid FROM target)
       OR x.from_item_container_guid = (SELECT guid FROM target)
       OR x.to_item_container_guid = (SELECT guid FROM target)

    UNION ALL
    SELECT e.occurred_at, 'User', t.name, array_to_string(ue.changed_fields, ', '),
           COALESCE(a.nameid, e.actor_guid::text), e.guid
    FROM user_events ue
    JOIN events e ON e.guid = ue.guid
    JOIN user_event_types t ON t.id = ue.user_event_type
    LEFT JOIN actors a ON a.guid = e.actor_guid
    WHERE ue.user_guid = (SELECT guid FROM target)

    UNION ALL
    SELECT e.occurred_at, 'UserGroup', t.name, array_to_string(ge.changed_fields, ', '),
           COALESCE(a.nameid, e.actor_guid::text), e.guid
    FROM user_group_events ge
    JOIN events e ON e.guid = ge.guid
    JOIN user_group_event_types t ON t.id = ge.user_group_event_type
    LEFT JOIN actors a ON a.guid = e.actor_guid
    WHERE ge.user_group_guid = (SELECT guid FROM target)

    UNION ALL
    SELECT e.occurred_at, 'ServiceAccount', t.name, array_to_string(se.changed_fields, ', '),
           COALESCE(a.nameid, e.actor_guid::text), e.guid
    FROM service_account_events se
    JOIN events e ON e.guid = se.guid
    JOIN service_account_event_types t ON t.id = se.service_account_event_type
    LEFT JOIN actors a ON a.guid = e.actor_guid
    WHERE se.service_account_guid = (SELECT guid FROM target)

    UNION ALL
    SELECT e.occurred_at, 'Partition', t.name, array_to_string(pe.changed_fields, ', '),
           COALESCE(a.nameid, e.actor_guid::text), e.guid
    FROM partition_events pe
    JOIN events e ON e.guid = pe.guid
    JOIN partition_event_types t ON t.id = pe.partition_event_type
    LEFT JOIN actors a ON a.guid = e.actor_guid
    WHERE pe.partition_guid = (SELECT guid FROM target)
) history
ORDER BY occurred_at, event_guid;
\endif
