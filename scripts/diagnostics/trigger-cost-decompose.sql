-- Decomposes the history trigger's write cost to see what can be removed while
-- keeping the as-of query feature. Same 25x2000 move workload in four configs.
-- Everything is restored at the end (exclusion constraint + read GiST re-created).

\timing on

CREATE OR REPLACE FUNCTION pg_temp.seed(n int) RETURNS void AS $$
DECLARE
    ca uuid := 'b79aeb6a-d8d9-42f1-9efd-6c8f9d5081ba';
    la uuid := '1988c7c0-8240-4089-bfab-b6d8c58ec8f2';
    c1 uuid := gen_random_uuid(); c2 uuid := gen_random_uuid(); g uuid;
BEGIN
    INSERT INTO entities (guid,entity_type,description) VALUES (c1,1,'TCX'),(c2,1,'TCX');
    INSERT INTO items (guid,article_guid,parent_item_container_guid,is_fixed,status)
        VALUES (c1,ca,NULL,false,1),(c2,ca,NULL,false,1);
    FOR i IN 1..n LOOP
        g := gen_random_uuid();
        INSERT INTO entities (guid,entity_type,description) VALUES (g,1,'TCX');
        INSERT INTO items (guid,article_guid,parent_item_container_guid,is_fixed,status) VALUES (g,la,c1,false,1);
    END LOOP;
    DROP TABLE IF EXISTS tcx_c; CREATE TABLE tcx_c AS SELECT c1 AS a, c2 AS b;
END $$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION pg_temp.churn(rounds int) RETURNS void AS $$
DECLARE a uuid := (SELECT a FROM tcx_c); b uuid := (SELECT b FROM tcx_c);
BEGIN
    FOR r IN 1..rounds LOOP
        UPDATE items SET parent_item_container_guid = CASE WHEN parent_item_container_guid=a THEN b ELSE a END
        WHERE parent_item_container_guid IN (a,b);
    END LOOP;
END $$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION pg_temp.run(label text) RETURNS void AS $$
BEGIN
    DELETE FROM entities WHERE description='TCX';
    PERFORM pg_temp.seed(2000);
END $$ LANGUAGE plpgsql;

-- A: current (exclusion constraint + read GiST, today's schema)
SELECT pg_temp.run('A');
VACUUM (ANALYZE) items, item_parent_container_history, item_container_metrics_dirty, entities;
\echo '>>> A: current (exclusion GiST + read GiST)'
SELECT pg_temp.churn(25);

-- B: drop the exclusion constraint only; keep the read GiST (feature intact)
ALTER TABLE item_parent_container_history DROP CONSTRAINT ex_item_parent_container_history_no_overlap;
SELECT pg_temp.run('B');
VACUUM (ANALYZE) items, item_parent_container_history, item_container_metrics_dirty, entities;
\echo '>>> B: no exclusion constraint, read GiST kept'
SELECT pg_temp.churn(25);

-- C: also drop the read GiST (btrees only) - approximates a from/to + btree redesign
DROP INDEX ix_item_parent_container_history_parent_valid_period;
SELECT pg_temp.run('C');
VACUUM (ANALYZE) items, item_parent_container_history, item_container_metrics_dirty, entities;
\echo '>>> C: btrees only (no GiST at all)'
SELECT pg_temp.churn(25);

-- Restore exactly.
\echo '>>> restoring schema'
CREATE INDEX ix_item_parent_container_history_parent_valid_period
    ON item_parent_container_history USING gist (parent_item_container_guid, valid_period);
DELETE FROM entities WHERE description='TCX';
ALTER TABLE item_parent_container_history
    ADD CONSTRAINT ex_item_parent_container_history_no_overlap
    EXCLUDE USING gist (item_guid WITH =, valid_period WITH &&);
DROP TABLE IF EXISTS tcx_c;
\echo '>>> restored'
