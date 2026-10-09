-- ═══════════════════════════════════════════════════════════════════════
-- Phase B2: FEFO Batch Reservation
-- Idempotent — safe to run multiple times.
-- ═══════════════════════════════════════════════════════════════════════

-- 1. Add reserved_quantity to inventory_stock (additive, default 0)
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'inventory_stock' AND column_name = 'reserved_quantity'
    ) THEN
        ALTER TABLE inventory_stock
            ADD COLUMN reserved_quantity NUMERIC(18,3) NOT NULL DEFAULT 0
                CHECK (reserved_quantity >= 0 AND quantity >= reserved_quantity);
    END IF;
END;
$$;

-- 2. Create request_item_batch_allocations table
CREATE TABLE IF NOT EXISTS request_item_batch_allocations (
    id                  UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
    request_item_id     UUID        NOT NULL REFERENCES request_items(id)  ON DELETE CASCADE,
    batch_id            UUID        NOT NULL REFERENCES material_batches(id) ON DELETE RESTRICT,
    location_id         UUID            REFERENCES storage_locations(id)    ON DELETE SET NULL,
    quantity            NUMERIC(18,3) NOT NULL CHECK (quantity > 0),
    -- Status: ACTIVE (reserved, not yet consumed), CONSUMED (gate completed),
    --         RELEASED (reservation cancelled — due to rejection/cancel/expiry),
    --         REALLOC (replaced by a re-approval after variance)
    status              VARCHAR(20) NOT NULL DEFAULT 'ACTIVE'
                            CHECK (status IN ('ACTIVE','CONSUMED','RELEASED','REALLOC')),
    allocated_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
    released_at         TIMESTAMPTZ,
    release_reason      VARCHAR(255),
    -- FK to inventory_stock row so we know which stock row was reserved
    stock_id            UUID        REFERENCES inventory_stock(id) ON DELETE SET NULL,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Indexes for common lookups
CREATE INDEX IF NOT EXISTS idx_riba_request_item
    ON request_item_batch_allocations (request_item_id);
CREATE INDEX IF NOT EXISTS idx_riba_batch
    ON request_item_batch_allocations (batch_id);
CREATE INDEX IF NOT EXISTS idx_riba_status
    ON request_item_batch_allocations (status)
    WHERE status = 'ACTIVE';

-- 3. Partial index on inventory_stock: fast lookup of rows with reservations
CREATE INDEX IF NOT EXISTS idx_stock_reserved
    ON inventory_stock (id)
    WHERE reserved_quantity > 0;

-- 4. Extend chk_request_status to include EXPIRED and PENDING_CHECK
--    (added by application code after the base schema was created).
--    Idempotent: drop & recreate only if the constraint definition is outdated.
DO $$
BEGIN
    -- Only recreate if EXPIRED is still missing from the constraint.
    IF EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'chk_request_status'
          AND conrelid = 'material_requests'::regclass
          AND pg_get_constraintdef(oid) NOT LIKE '%EXPIRED%'
    ) THEN
        ALTER TABLE material_requests DROP CONSTRAINT IF EXISTS chk_request_status;
        ALTER TABLE material_requests
            ADD CONSTRAINT chk_request_status CHECK (status IN (
                'DRAFT',
                'SUBMITTED',
                'PENDING_CHECK',
                'REJECTED_CHECK',
                'CHECKED',
                'PENDING_APPROVAL',
                'REJECTED_APPROVAL',
                'APPROVED',
                'READY_FOR_GATE',
                'COMPLETED',
                'CANCELLED',
                'EXPIRED'
            ));
    END IF;
END;
$$;
