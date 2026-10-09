-- ═══════════════════════════════════════════════════════════════════════
-- MANUAL DEV-ONLY SCRIPT (LOCAL DEBUGGING / DIRTY TEST DB CLEANUP ONLY)
-- WARNING: NEVER RUN AGAINST MAIN OR PRODUCTION DATABASE.
-- NEVER RUN AS AN AUTOMATED MIGRATION OR ON STARTUP.
-- The production ledger is strictly append-only; corrections must be
-- handled via ADJUSTMENT transactions, and stock drift must be detected
-- by reconciliation, not silently auto-synced.
-- ═══════════════════════════════════════════════════════════════════════

BEGIN;

-- Disable immutable ledger trigger for the repair migration
ALTER TABLE public.inventory_transactions DISABLE TRIGGER trg_inventory_transactions_immutable;

-- Step 1: Compute the correct chain values per (batch_id, location_id) in Seq order.
-- For each group, the first row starts at 0 (or first_qty if initial tx was OUT);
-- each subsequent row's quantity_before equals the previous row's quantity_after.
WITH ordered AS (
    SELECT
        id,
        batch_id,
        location_id,
        seq,
        transaction_type,
        quantity,
        CASE WHEN transaction_type IN ('OUT', 'WASTAGE') THEN -quantity ELSE quantity END AS delta,
        FIRST_VALUE(transaction_type) OVER (
            PARTITION BY batch_id, location_id
            ORDER BY seq
        ) AS first_type,
        FIRST_VALUE(quantity) OVER (
            PARTITION BY batch_id, location_id
            ORDER BY seq
        ) AS first_qty
    FROM inventory_transactions
    WHERE batch_id IS NOT NULL
),
chained AS (
    SELECT
        o.id,
        o.batch_id,
        o.location_id,
        o.seq,
        (CASE WHEN o.first_type IN ('OUT', 'WASTAGE') THEN o.first_qty ELSE 0 END)
        + SUM(o.delta) OVER (
            PARTITION BY o.batch_id, o.location_id
            ORDER BY o.seq
        ) - o.delta AS correct_before,
        (CASE WHEN o.first_type IN ('OUT', 'WASTAGE') THEN o.first_qty ELSE 0 END)
        + SUM(o.delta) OVER (
            PARTITION BY o.batch_id, o.location_id
            ORDER BY o.seq
        ) AS correct_after
    FROM ordered o
)
UPDATE inventory_transactions t
SET
    quantity_before = c.correct_before,
    quantity_after  = c.correct_after
FROM chained c
WHERE t.id = c.id
  AND (t.quantity_before <> c.correct_before OR t.quantity_after <> c.correct_after);

-- Re-enable immutable ledger trigger
ALTER TABLE public.inventory_transactions ENABLE TRIGGER trg_inventory_transactions_immutable;

-- Step 3: Verify — count any remaining chain breaks after repair
DO $$
DECLARE
    break_count INTEGER;
BEGIN
    WITH ordered AS (
        SELECT
            id, batch_id, location_id, seq,
            quantity_before, quantity_after,
            LAG(quantity_after) OVER (PARTITION BY batch_id, location_id ORDER BY seq) AS prev_after,
            ROW_NUMBER() OVER (PARTITION BY batch_id, location_id ORDER BY seq) AS rn
        FROM inventory_transactions
        WHERE batch_id IS NOT NULL
    )
    SELECT COUNT(*)
    INTO break_count
    FROM ordered
    WHERE
        (rn = 1 AND quantity_before <> 0)
        OR (rn > 1 AND quantity_before <> prev_after);

    IF break_count > 0 THEN
        RAISE WARNING 'Chain repair complete but % break(s) still detected. Manual review required.', break_count;
    ELSE
        RAISE NOTICE 'Chain repair complete. No chain breaks detected.';
    END IF;
END $$;

COMMIT;
