-- One timed churn run, used for a paired old-schema vs new-schema comparison.
-- Run it once before applying the ReplaceContainerHistoryRangeWithFromTo migration and once after,
-- on a quiet machine, so the two \timing numbers are comparable.
--
-- Seed values: item entity_type=1, status Active=1,
--   container article b79aeb6a-d8d9-42f1-9efd-6c8f9d5081ba, leaf article 1988c7c0-8240-4089-bfab-b6d8c58ec8f2.

\timing on

CREATE OR REPLACE FUNCTION pg_temp.seed(n int) RETURNS void AS $$
DECLARE
    ca uuid := 'b79aeb6a-d8d9-42f1-9efd-6c8f9d5081ba';
    la uuid := '1988c7c0-8240-4089-bfab-b6d8c58ec8f2';
    c1 uuid := gen_random_uuid(); c2 uuid := gen_random_uuid(); g uuid;
BEGIN
    INSERT INTO entities (guid,entity_type,description) VALUES (c1,1,'HCX'),(c2,1,'HCX');
    INSERT INTO items (guid,article_guid,parent_item_container_guid,is_fixed,status)
        VALUES (c1,ca,NULL,false,1),(c2,ca,NULL,false,1);
    FOR i IN 1..n LOOP
        g := gen_random_uuid();
        INSERT INTO entities (guid,entity_type,description) VALUES (g,1,'HCX');
        INSERT INTO items (guid,article_guid,parent_item_container_guid,is_fixed,status) VALUES (g,la,c1,false,1);
    END LOOP;
    DROP TABLE IF EXISTS hcx_c; CREATE TABLE hcx_c AS SELECT c1 AS a, c2 AS b;
END $$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION pg_temp.churn(rounds int) RETURNS void AS $$
DECLARE a uuid := (SELECT a FROM hcx_c); b uuid := (SELECT b FROM hcx_c);
BEGIN
    FOR r IN 1..rounds LOOP
        UPDATE items SET parent_item_container_guid = CASE WHEN parent_item_container_guid=a THEN b ELSE a END
        WHERE parent_item_container_guid IN (a,b);
    END LOOP;
END $$ LANGUAGE plpgsql;

DELETE FROM entities WHERE description='HCX';
SELECT pg_temp.seed(2000);
VACUUM (ANALYZE) items, item_parent_container_history, item_container_metrics_dirty, entities;

\echo '>>> CHURN: 25 rounds x 2000 moves'
SELECT pg_temp.churn(25);
SELECT 'history rows written' AS label, count(*) FROM item_parent_container_history;

DELETE FROM entities WHERE description='HCX';
DROP TABLE IF EXISTS hcx_c;
\echo '>>> done, data cleaned'
