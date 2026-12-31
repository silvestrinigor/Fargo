-- Controlled experiment: does read latency rise under heavy write load, and why?
-- Runs against the real Fargo schema and its real triggers. Raw SQL writes still
-- fire the DB-level triggers (history + metrics-dirty), so this faithfully tests
-- write amplification and bloat (hypotheses H1/H2). It does NOT exercise the
-- app-level OutboxSaveChangesInterceptor (part of H3) - that needs the app.
--
-- Seed values discovered from this database:
--   item entity_type = 1, status Active = 1
--   container article = b79aeb6a-d8d9-42f1-9efd-6c8f9d5081ba (article_type 5)
--   leaf article      = 1988c7c0-8240-4089-bfab-b6d8c58ec8f2 (article_type 1)

\timing on
\set ITEMS 2000
\set ROUNDS 25

-- Clean any prior run.
DELETE FROM entities WHERE description = 'WLX-EXPERIMENT';

-- ---------------------------------------------------------------------------
-- Seed: two container items (C1, C2) and :ITEMS leaf items inside C1.
-- ---------------------------------------------------------------------------
DO $$
DECLARE
    container_article uuid := 'b79aeb6a-d8d9-42f1-9efd-6c8f9d5081ba';
    leaf_article      uuid := '1988c7c0-8240-4089-bfab-b6d8c58ec8f2';
    c1 uuid := gen_random_uuid();
    c2 uuid := gen_random_uuid();
    g  uuid;
    n  int := 2000;
BEGIN
    INSERT INTO entities (guid, entity_type, description) VALUES (c1, 1, 'WLX-EXPERIMENT'), (c2, 1, 'WLX-EXPERIMENT');
    INSERT INTO items (guid, article_guid, parent_item_container_guid, is_fixed, status)
        VALUES (c1, container_article, NULL, false, 1), (c2, container_article, NULL, false, 1);

    FOR i IN 1..n LOOP
        g := gen_random_uuid();
        INSERT INTO entities (guid, entity_type, description) VALUES (g, 1, 'WLX-EXPERIMENT');
        INSERT INTO items (guid, article_guid, parent_item_container_guid, is_fixed, status)
            VALUES (g, leaf_article, c1, false, 1);
    END LOOP;

    -- Remember the two containers for the churn step.
    CREATE TEMP TABLE wlx(c1 uuid, c2 uuid) ON COMMIT DROP;  -- dropped at end of session anyway
    INSERT INTO wlx VALUES (c1, c2);
END $$;

-- Persist container ids across statements (temp-on-commit-drop won't survive), store in a real table.
DROP TABLE IF EXISTS wlx_containers;
CREATE TABLE wlx_containers AS
SELECT guid, row_number() OVER (ORDER BY guid) AS n
FROM items WHERE parent_item_container_guid IS NULL
  AND guid IN (SELECT guid FROM entities WHERE description = 'WLX-EXPERIMENT');

-- Fresh statistics and no residual dead tuples before the baseline.
VACUUM (ANALYZE) items, item_parent_container_history, item_container_metrics_dirty, entities;

\echo '===== BASELINE (clean table) ====='
\echo '--- read A: inventory aggregate (seq scan over items) ---'
EXPLAIN (ANALYZE, BUFFERS, COSTS off)
SELECT parent_item_container_guid, count(*)
FROM items
WHERE parent_item_container_guid IS NOT NULL
GROUP BY parent_item_container_guid;

\echo '--- read B: metrics-dirty drain scan (the OutboxRepository/metrics pattern) ---'
EXPLAIN (ANALYZE, BUFFERS, COSTS off)
SELECT container_guid
FROM item_container_metrics_dirty
ORDER BY marked_at, container_guid
LIMIT 50;

\echo '--- table/index sizes at baseline ---'
SELECT relname,
       pg_size_pretty(pg_table_size(relid))   AS heap,
       pg_size_pretty(pg_indexes_size(relid)) AS idx,
       n_live_tup, n_dead_tup
FROM pg_stat_user_tables
WHERE relname IN ('items','item_parent_container_history','item_container_metrics_dirty')
ORDER BY relname;

-- ---------------------------------------------------------------------------
-- Simulate sustained write load that outpaces autovacuum (what happens during
-- a write burst). Turn autovacuum off on the hot tables so vacuum "falls
-- behind", exactly the condition heavy writes create, then churn.
-- ---------------------------------------------------------------------------
ALTER TABLE items SET (autovacuum_enabled = false);
ALTER TABLE item_parent_container_history SET (autovacuum_enabled = false);
ALTER TABLE item_container_metrics_dirty SET (autovacuum_enabled = false);

\echo '===== APPLYING WRITE CHURN (25 rounds x 2000 item moves) ====='
DO $$
DECLARE
    c1 uuid := (SELECT guid FROM wlx_containers WHERE n = 1);
    c2 uuid := (SELECT guid FROM wlx_containers WHERE n = 2);
    rounds int := 25;
BEGIN
    FOR r IN 1..rounds LOOP
        -- Move every leaf item to the other container. Fires tr_item_parent_container_history
        -- (GiST exclusion history rows) and tr_item_container_metrics_mark_items (dirty marks).
        UPDATE items
        SET parent_item_container_guid = CASE WHEN parent_item_container_guid = c1 THEN c2 ELSE c1 END
        WHERE parent_item_container_guid IN (c1, c2);

        -- Drain the dirty queue like the metrics worker does: insert+delete churn on that table.
        DELETE FROM item_container_metrics_dirty
        WHERE container_guid IN (
            SELECT container_guid FROM item_container_metrics_dirty
            ORDER BY marked_at, container_guid FOR UPDATE SKIP LOCKED);
    END LOOP;
END $$;

\echo '===== AFTER CHURN (vacuum has fallen behind) ====='
\echo '--- dead tuples / sizes now ---'
SELECT relname,
       pg_size_pretty(pg_table_size(relid))   AS heap,
       pg_size_pretty(pg_indexes_size(relid)) AS idx,
       n_live_tup, n_dead_tup
FROM pg_stat_user_tables
WHERE relname IN ('items','item_parent_container_history','item_container_metrics_dirty')
ORDER BY relname;

\echo '--- read A again: same inventory aggregate ---'
EXPLAIN (ANALYZE, BUFFERS, COSTS off)
SELECT parent_item_container_guid, count(*)
FROM items
WHERE parent_item_container_guid IS NOT NULL
GROUP BY parent_item_container_guid;

\echo '--- read B again: same metrics-dirty drain scan ---'
EXPLAIN (ANALYZE, BUFFERS, COSTS off)
SELECT container_guid
FROM item_container_metrics_dirty
ORDER BY marked_at, container_guid
LIMIT 50;

-- ---------------------------------------------------------------------------
-- Prove bloat was the cause: vacuum and re-measure.
-- ---------------------------------------------------------------------------
\echo '===== AFTER MANUAL VACUUM (proving causation) ====='
VACUUM (ANALYZE) items, item_container_metrics_dirty;

\echo '--- read A once more ---'
EXPLAIN (ANALYZE, BUFFERS, COSTS off)
SELECT parent_item_container_guid, count(*)
FROM items
WHERE parent_item_container_guid IS NOT NULL
GROUP BY parent_item_container_guid;

\echo '--- read B once more ---'
EXPLAIN (ANALYZE, BUFFERS, COSTS off)
SELECT container_guid
FROM item_container_metrics_dirty
ORDER BY marked_at, container_guid
LIMIT 50;

-- ---------------------------------------------------------------------------
-- Cleanup.
-- ---------------------------------------------------------------------------
ALTER TABLE items SET (autovacuum_enabled = true);
ALTER TABLE item_parent_container_history SET (autovacuum_enabled = true);
ALTER TABLE item_container_metrics_dirty SET (autovacuum_enabled = true);
DROP TABLE IF EXISTS wlx_containers;
DELETE FROM entities WHERE description = 'WLX-EXPERIMENT';
\echo '===== DONE (experiment data removed) ====='
