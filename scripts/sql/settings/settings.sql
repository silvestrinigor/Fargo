-- The settings stored in the database (such as event and audit log retention), with who changed them last. A
-- setting can apply to everything or to one kind of event.
--
-- Example:
--   psql "$FARGO_DB" -f scripts/sql/settings/settings.sql

SELECT
    k.name AS setting,
    COALESCE(et.name, '(all)') AS scope,
    s.value,
    s.updated_at,
    COALESCE(a.nameid, s.updated_by_actor_guid::text) AS updated_by
FROM settings s
JOIN setting_keys k ON k.id = s.key
LEFT JOIN event_types et ON et.id = s.scope
LEFT JOIN actors a ON a.guid = s.updated_by_actor_guid
ORDER BY k.name, scope;