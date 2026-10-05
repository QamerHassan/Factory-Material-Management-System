-- Phase 6: QR + Gate Workflow & Inventory Ledger Hardening
-- Remind user to take a pg_dump backup before applying in production.

-- 1. Add confirmed_quantity to request_items
ALTER TABLE public.request_items ADD COLUMN IF NOT EXISTS confirmed_quantity NUMERIC(18,3);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_confirmed_quantity'
    ) THEN
        ALTER TABLE public.request_items 
        ADD CONSTRAINT chk_confirmed_quantity 
        CHECK (confirmed_quantity IS NULL OR confirmed_quantity >= 0);
    END IF;
END $$;

-- 2. Add scan_method to gate_transactions
ALTER TABLE public.gate_transactions ADD COLUMN IF NOT EXISTS scan_method VARCHAR(10);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_scan_method'
    ) THEN
        ALTER TABLE public.gate_transactions 
        ADD CONSTRAINT chk_scan_method 
        CHECK (scan_method IS NULL OR scan_method IN ('QR', 'MANUAL'));
    END IF;
END $$;

-- Ensure quantity_before and quantity_after exist on inventory_transactions (if not already present)
ALTER TABLE public.inventory_transactions ADD COLUMN IF NOT EXISTS quantity_before NUMERIC(18,3);
ALTER TABLE public.inventory_transactions ADD COLUMN IF NOT EXISTS quantity_after NUMERIC(18,3);

-- 3. Ledger immutability: trigger on inventory_transactions blocking UPDATE and DELETE
CREATE OR REPLACE FUNCTION trg_fn_prevent_inventory_transaction_modifications()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'inventory_transactions is an immutable append-only ledger. UPDATE and DELETE operations are not permitted. Corrections must be recorded as new ADJUSTMENT transactions.';
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_inventory_transactions_immutable ON public.inventory_transactions;

CREATE TRIGGER trg_inventory_transactions_immutable
BEFORE UPDATE OR DELETE ON public.inventory_transactions
FOR EACH ROW
EXECUTE FUNCTION trg_fn_prevent_inventory_transaction_modifications();

-- 4. Indexes for gate and inventory ledger queries
CREATE INDEX IF NOT EXISTS idx_inventory_transactions_material_created 
ON public.inventory_transactions (material_id, created_at DESC);

CREATE INDEX IF NOT EXISTS idx_gate_transactions_operator_confirmed 
ON public.gate_transactions (gate_operator_id, confirmed_at DESC);

CREATE INDEX IF NOT EXISTS idx_gate_transactions_request_id
ON public.gate_transactions (request_id);
