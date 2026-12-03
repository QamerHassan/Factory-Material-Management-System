-- ═══════════════════════════════════════════════════════════════════════
-- Phase C2: Production Orders & FEFO Batch Allocation
-- Idempotent — safe to run multiple times.
-- ═══════════════════════════════════════════════════════════════════════

-- 1. Create production_orders table
CREATE TABLE IF NOT EXISTS production_orders (
    id                      UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    order_number            VARCHAR(50)     NOT NULL UNIQUE,
    recipe_id               UUID            NOT NULL REFERENCES recipes(id) ON DELETE RESTRICT,
    recipe_version          INT             NOT NULL,
    planned_output_quantity NUMERIC(18,4)   NOT NULL CHECK (planned_output_quantity > 0),
    planned_date            TIMESTAMPTZ     NOT NULL,
    status                  VARCHAR(30)     NOT NULL DEFAULT 'DRAFT'
                            CHECK (status IN ('DRAFT', 'PENDING_APPROVAL', 'APPROVED', 'IN_PRODUCTION', 'COMPLETED', 'REJECTED', 'CANCELLED')),
    created_by_id           UUID            NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    approved_by_id          UUID            REFERENCES users(id) ON DELETE RESTRICT,
    started_by_id           UUID            REFERENCES users(id) ON DELETE RESTRICT,
    remarks                 VARCHAR(1000),
    approved_at             TIMESTAMPTZ,
    started_at              TIMESTAMPTZ,
    completed_at            TIMESTAMPTZ,
    cancelled_at            TIMESTAMPTZ,
    rejected_at             TIMESTAMPTZ,
    created_at              TIMESTAMPTZ     NOT NULL DEFAULT now(),
    updated_at              TIMESTAMPTZ     NOT NULL DEFAULT now(),
    row_version             INT             NOT NULL DEFAULT 0,
    CONSTRAINT chk_po_diff_users CHECK (approved_by_id IS NULL OR approved_by_id <> created_by_id)
);

CREATE INDEX IF NOT EXISTS idx_production_orders_status
    ON production_orders (status);

CREATE INDEX IF NOT EXISTS idx_production_orders_recipe_id
    ON production_orders (recipe_id);

CREATE INDEX IF NOT EXISTS idx_production_orders_created_by
    ON production_orders (created_by_id);

-- 2. Create production_order_status_history table
CREATE TABLE IF NOT EXISTS production_order_status_history (
    id                      UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    production_order_id     UUID            NOT NULL REFERENCES production_orders(id) ON DELETE CASCADE,
    from_status             VARCHAR(30)     NOT NULL,
    to_status               VARCHAR(30)     NOT NULL,
    changed_by_id           UUID            REFERENCES users(id) ON DELETE RESTRICT,
    changed_at              TIMESTAMPTZ     NOT NULL DEFAULT now(),
    remarks                 VARCHAR(1000)
);

CREATE INDEX IF NOT EXISTS idx_posh_order_id
    ON production_order_status_history (production_order_id);

-- 3. Create production_order_batch_allocations table
CREATE TABLE IF NOT EXISTS production_order_batch_allocations (
    id                      UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    production_order_id     UUID            NOT NULL REFERENCES production_orders(id) ON DELETE CASCADE,
    recipe_line_id          UUID            REFERENCES recipe_lines(id) ON DELETE RESTRICT,
    material_id             UUID            NOT NULL REFERENCES materials(id) ON DELETE RESTRICT,
    batch_id                UUID            NOT NULL REFERENCES material_batches(id) ON DELETE RESTRICT,
    stock_id                UUID            REFERENCES inventory_stock(id) ON DELETE RESTRICT,
    location_id             UUID            REFERENCES storage_locations(id) ON DELETE RESTRICT,
    quantity                NUMERIC(18,4)   NOT NULL CHECK (quantity > 0),
    status                  VARCHAR(20)     NOT NULL DEFAULT 'ACTIVE'
                            CHECK (status IN ('ACTIVE', 'RELEASED', 'CONSUMED')),
    allocated_at            TIMESTAMPTZ     NOT NULL DEFAULT now(),
    released_at             TIMESTAMPTZ,
    release_reason          VARCHAR(500),
    created_at              TIMESTAMPTZ     NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_poba_order_id
    ON production_order_batch_allocations (production_order_id);

CREATE INDEX IF NOT EXISTS idx_poba_material_id
    ON production_order_batch_allocations (material_id);

CREATE INDEX IF NOT EXISTS idx_poba_batch_id
    ON production_order_batch_allocations (batch_id);

CREATE INDEX IF NOT EXISTS idx_poba_status
    ON production_order_batch_allocations (status);
