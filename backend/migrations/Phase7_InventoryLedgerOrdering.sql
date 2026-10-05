-- Phase 7: Inventory Ledger Ordering & Index Hardening
-- Remind user to take a pg_dump backup before applying in production.

-- 1. Deterministic ledger order: Add seq BIGINT GENERATED ALWAYS AS IDENTITY to inventory_transactions
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 
        FROM information_schema.columns 
        WHERE table_schema = 'public' 
          AND table_name = 'inventory_transactions' 
          AND column_name = 'seq'
    ) THEN
        ALTER TABLE public.inventory_transactions ADD COLUMN seq BIGINT GENERATED ALWAYS AS IDENTITY;
    END IF;
END $$;

-- 2. Indexes for efficient stock ledger and transaction querying
CREATE INDEX IF NOT EXISTS idx_inv_trans_material_seq ON public.inventory_transactions(material_id, seq);
CREATE INDEX IF NOT EXISTS idx_inv_trans_created ON public.inventory_transactions(created_at);
CREATE INDEX IF NOT EXISTS idx_inv_trans_type_created ON public.inventory_transactions(transaction_type, created_at);
CREATE INDEX IF NOT EXISTS idx_inv_trans_request ON public.inventory_transactions(request_id);
