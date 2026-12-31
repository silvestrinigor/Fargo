-- Measures the write-path cost of tr_item_parent_container_history in isolation.
-- Same workload run twice under identical, freshly-vacuumed conditions: once with
-- the trigger enabled (today), once with only that trigger disabled. Every other
-- trigger (metrics marks, FKs) stays active in both runs, so the delta is this
-- trigger's contribution alone. Fully reversible: the trigger is re-enabled at the end.
--
-- Seed values: item entity_type=1, status Active=1,
--   container article b79aeb6a-d8d9-42f1-9efd-6c8f9d5081ba, leaf article 1988c7c0-8240-4089-bfab-b6d8c58ec8f2.

\timing on

CREATE OR REPLACE FUNCTION pg_temp.seed(n int) RETURNS void AS $$
DECLARE
    container_article uuid := 'b79aeb6a-d8d9-42f1-9efd-6c8f9d5081ba';
    leaf_article      uuid := '1988c7c0-8240-4089-bfab-b6d8c58ec8f2';
    c1 uuid := gen_random_uuid();
    c2 uuid := gen_random_uuid();
    g  uuid;
BEGIN
    INSERT INTO entities (guid, entity_type, description) VALUES (c1,1,'TCX'),(c2,1,'TCX');
    INSERT INTO items (guid, article_guid, parent_item_container_guid, is_fixed, status)
        VALUES (c1,container_article,NULL,false,1),(c2,container_article,NULL,false,1);
    FOR i IN 1..n LOOP
        g := gen_random_uuid();
        INSERT INTO entities (guid, entity_type, description) VALUES (g,1,'TCX');
        INSERT INTO items (guid, article_guid, parent_item_container_guid, is_fixed, status)
            VALUES (g, leaf_article, c1, false, 1);
    END LOOP;
    DROP TABLE IF EXISTS tcx_c;
    CREATE TABLE tcx_c AS SELECT c1 AS a, c2 AS b;
END $$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION pg_temp.churn(rounds int) RETURNS void AS $$
DECLARE a uuid := (SELECT a FROM tcx_c); b uuid := (SELECT b FROM tcx_c);
BEGIN
    FOR r IN 1..rounds LOOP
        UPDATE items SET parent_item_container_guid =
            CASE WHEN parent_item_container_guid = a THEN b ELSE a END
        WHERE parent_item_container_guid IN (a, b);
    END LOOP;
END $$ LANGUAGE plpgsql;

-- ===== RUN A: trigger ENABLED (current behaviour) =====
DELETE FROM entities WHERE description = 'TCX';
SELECT pg_temp.seed(2000);
VACUUM (ANALYZE) items, item_parent_container_history, item_container_metrics_dirty, entities;
\echo '>>> RUN A (history trigger ENABLED): 25 rounds x 2000 moves'
SELECT pg_temp.churn(25);
SELECT 'A rows in history' AS label, count(*) FROM item_parent_container_history;

-- ===== RUN B: only the history trigger DISABLED =====
DELETE FROM entities WHERE description = 'TCX';
ALTER TABLE items DISABLE TRIGGER tr_item_parent_container_history;
SELECT pg_temp.seed(2000);
VACUUM (ANALYZE) items, item_parent_container_history, item_container_metrics_dirty, entities;
\echo '>>> RUN B (history trigger DISABLED): identical 25 rounds x 2000 moves'
SELECT pg_temp.churn(25);
SELECT 'B rows in history' AS label, count(*) FROM item_parent_container_history;

-- Restore.
ALTER TABLE items ENABLE TRIGGER tr_item_parent_container_history;
DELETE FROM entities WHERE description = 'TCX';
DROP TABLE IF EXISTS tcx_c;
\echo '>>> restored: trigger re-enabled, experiment data removed'
