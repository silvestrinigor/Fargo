-- Write-contention / read-slowdown diagnostics for the Fargo PostgreSQL database.
--
-- Run this against the database that is ACTUALLY slow (the one that has taken the
-- heavy write load). A freshly migrated local database will not show the problem,
-- because bloat and a held-back vacuum horizon are accumulated state.
--
-- Usage:
--   psql "<connection-string>" -f write-contention-diagnostics.sql
-- or paste each block into any SQL client.
--
-- Each block is labelled with the hypothesis it tests. Read the "CONFIRMS IF" note.


-- ============================================================================
-- H2: Queue-table / hot-table bloat  (the prime suspect for "reads slow only
--     when writes are heavy"). Dead tuples the reader must scan past.
-- CONFIRMS IF: the hot tables (outbox_messages, item_container_metrics_dirty,
--     items, item_events, item_parent_container_history) show a high
--     dead_pct and/or last_autovacuum far in the past relative to write rate.
-- ============================================================================
SELECT
    relname,
    n_live_tup,
    n_dead_tup,
    CASE WHEN n_live_tup + n_dead_tup = 0 THEN 0
         ELSE round(100.0 * n_dead_tup / (n_live_tup + n_dead_tup), 1)
    END                                           AS dead_pct,
    n_mod_since_analyze,
    last_autovacuum,
    last_autoanalyze,
    autovacuum_count,
    pg_size_pretty(pg_total_relation_size(relid)) AS total_size
FROM pg_stat_user_tables
ORDER BY n_dead_tup DESC
LIMIT 25;


-- ============================================================================
-- H3: Long-running transactions holding the xmin horizon back, which stops
--     autovacuum from reclaiming dead tuples (the feedback loop).
-- CONFIRMS IF: any state='active'/'idle in transaction' row has a large
--     xact_age, or backend_xmin is far behind. "idle in transaction" is the
--     worst offender.
-- ============================================================================
SELECT
    pid,
    state,
    now() - xact_start  AS xact_age,
    now() - query_start AS query_age,
    wait_event_type,
    wait_event,
    backend_xmin,
    age(backend_xmin)   AS xmin_age,
    left(regexp_replace(query, '\s+', ' ', 'g'), 120) AS query
FROM pg_stat_activity
WHERE backend_type = 'client backend'
  AND state <> 'idle'
ORDER BY xact_start NULLS LAST
LIMIT 25;

-- Oldest transaction still pinning the vacuum horizon, database-wide:
SELECT
    max(age(backend_xmin)) AS oldest_xmin_age,
    count(*) FILTER (WHERE state = 'idle in transaction') AS idle_in_txn
FROM pg_stat_activity
WHERE backend_xmin IS NOT NULL;


-- ============================================================================
-- H1 / H4: Lock waits. One writer blocking another on the metrics-dirty
--     ON CONFLICT insert, the GiST exclusion constraint, or an advisory lock.
-- CONFIRMS IF: rows appear here at all under load (blocked -> blocking chains).
-- ============================================================================
SELECT
    waiting.pid                                   AS waiting_pid,
    waiting.wait_event_type,
    waiting.wait_event,
    now() - waiting.query_start                   AS waiting_for,
    blocking.pid                                  AS blocking_pid,
    left(regexp_replace(waiting.query, '\s+', ' ', 'g'), 80)  AS waiting_query,
    left(regexp_replace(blocking.query, '\s+', ' ', 'g'), 80) AS blocking_query
FROM pg_stat_activity AS waiting
JOIN LATERAL unnest(pg_blocking_pids(waiting.pid)) AS blocked(pid) ON true
JOIN pg_stat_activity AS blocking ON blocking.pid = blocked.pid
ORDER BY waiting_for DESC;

-- Advisory-lock contention (article stock lock 0x5EC0_57C4 = 1589200324, and
-- any hierarchy/containment locks). Nonzero rows mean writers are serialising.
SELECT mode, count(*)
FROM pg_locks
WHERE locktype = 'advisory'
GROUP BY mode;


-- ============================================================================
-- H2 (size view): is a hot index far larger than its live data warrants?
--     Compares index size to table size; a queue table whose indexes dwarf a
--     tiny live row count is the classic bloat signature.
-- ============================================================================
SELECT
    c.relname,
    pg_size_pretty(pg_table_size(c.oid))   AS heap_size,
    pg_size_pretty(pg_indexes_size(c.oid)) AS index_size,
    s.n_live_tup
FROM pg_class c
JOIN pg_namespace n ON n.oid = c.relnamespace
JOIN pg_stat_user_tables s ON s.relid = c.oid
WHERE n.nspname = 'public'
  AND c.relname IN (
        'outbox_messages', 'item_container_metrics_dirty',
        'item_parent_container_history', 'items', 'item_events', 'stock_events')
ORDER BY pg_total_relation_size(c.oid) DESC;


-- ============================================================================
-- Top queries by total time. Needs the pg_stat_statements extension
-- (CREATE EXTENSION pg_stat_statements; and shared_preload_libraries).
-- CONFIRMS which query the user means by "the query", with real numbers:
--     mean_exec_time, and shared_blks_read/hit (high reads vs rows = bloat).
-- ============================================================================
SELECT
    round(total_exec_time::numeric, 1)        AS total_ms,
    calls,
    round(mean_exec_time::numeric, 2)         AS mean_ms,
    rows,
    shared_blks_hit,
    shared_blks_read,
    left(regexp_replace(query, '\s+', ' ', 'g'), 120) AS query
FROM pg_stat_statements
ORDER BY total_exec_time DESC
LIMIT 20;


-- ============================================================================
-- Per-query proof. Replace the body with the actual slow query. BUFFERS is the
-- point: if "Buffers: shared read/hit" is huge relative to "rows", the query is
-- reading bloat, not data -> confirms H2.
-- ============================================================================
-- EXPLAIN (ANALYZE, BUFFERS, VERBOSE)
-- <paste the slow query here>;
