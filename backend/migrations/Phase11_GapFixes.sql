-- Phase 11: System Gap Fixes (Gaps 1, 2, 4, 5, 6, 7)
-- Sweets and Bakery Factory MMS
-- Note: Gap 3 (Stock Reservation) is deferred to future FEFO/batch tracking phase.

-- 1. Material Requests: Add gate variance remarks and expiry timestamp
ALTER TABLE public.material_requests ADD COLUMN IF NOT EXISTS gate_variance_remarks TEXT;
ALTER TABLE public.material_requests ADD COLUMN IF NOT EXISTS expires_at TIMESTAMPTZ;

CREATE INDEX IF NOT EXISTS idx_material_requests_expires_at 
ON public.material_requests (expires_at) 
WHERE status = 'READY_FOR_GATE';

-- 2. Materials: Add material-level gate variance tolerance percentage (null = use unit default)
ALTER TABLE public.materials ADD COLUMN IF NOT EXISTS gate_variance_tolerance_pct NUMERIC(5,2);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_gate_variance_tolerance_pct'
    ) THEN
        ALTER TABLE public.materials 
        ADD CONSTRAINT chk_gate_variance_tolerance_pct 
        CHECK (gate_variance_tolerance_pct IS NULL OR (gate_variance_tolerance_pct >= 0 AND gate_variance_tolerance_pct <= 100));
    END IF;
END $$;

-- 3. Units: Add unit_type ('WEIGHT_VOLUME' vs 'COUNTED') for unit-type default tolerance
ALTER TABLE public.units ADD COLUMN IF NOT EXISTS unit_type VARCHAR(20) NOT NULL DEFAULT 'COUNTED';

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_unit_type'
    ) THEN
        ALTER TABLE public.units 
        ADD CONSTRAINT chk_unit_type 
        CHECK (unit_type IN ('WEIGHT_VOLUME', 'COUNTED'));
    END IF;
END $$;

-- Set unit types for known standard units
UPDATE public.units SET unit_type = 'WEIGHT_VOLUME' WHERE UPPER(abbreviation) IN ('KG', 'G', 'LTR', 'ML');
UPDATE public.units SET unit_type = 'COUNTED' WHERE UPPER(abbreviation) IN ('PCS', 'BOX', 'DOZEN', 'TRAY', 'MTR');

-- 4. Users: Add must_change_password flag
ALTER TABLE public.users ADD COLUMN IF NOT EXISTS must_change_password BOOLEAN NOT NULL DEFAULT false;

-- 5. QR Codes: Add token_nonce for cryptographic signature binding
ALTER TABLE public.qr_codes ADD COLUMN IF NOT EXISTS token_nonce VARCHAR(16);

-- 6. Stock Adjustment Requests (Audit-safe, dual-custody stock adjustments)
CREATE TABLE IF NOT EXISTS public.stock_adjustment_requests (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    material_id UUID NOT NULL REFERENCES public.materials(id),
    adjustment_type VARCHAR(10) NOT NULL,
    quantity NUMERIC(18,3) NOT NULL,
    reason TEXT NOT NULL,
    status VARCHAR(20) NOT NULL DEFAULT 'PENDING',
    created_by UUID NOT NULL REFERENCES public.users(id),
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    decided_by UUID REFERENCES public.users(id),
    decided_at TIMESTAMPTZ,
    decision_remarks TEXT,
    CONSTRAINT chk_adj_type CHECK (adjustment_type IN ('IN', 'OUT')),
    CONSTRAINT chk_adj_qty CHECK (quantity > 0),
    CONSTRAINT chk_adj_status CHECK (status IN ('PENDING', 'APPROVED', 'REJECTED')),
    CONSTRAINT chk_adj_segregation CHECK (created_by <> decided_by OR decided_by IS NULL)
);

CREATE INDEX IF NOT EXISTS idx_stock_adjustment_requests_status 
ON public.stock_adjustment_requests (status);

CREATE INDEX IF NOT EXISTS idx_stock_adjustment_requests_material 
ON public.stock_adjustment_requests (material_id);

-- 7. Seed inventory.adjust permission & clean up ADMIN segregation permissions
INSERT INTO public.permissions (id, name, description, created_at)
SELECT gen_random_uuid(), 'inventory.adjust', 'Can request or decide inventory stock adjustments', NOW()
WHERE NOT EXISTS (SELECT 1 FROM public.permissions WHERE name = 'inventory.adjust');

-- Ensure ADMIN role does NOT have check.perform, approval.decide, or gate.confirm (Segregation of Duties)
DELETE FROM public.role_permissions
WHERE role_id IN (SELECT id FROM public.roles WHERE name = 'ADMIN')
  AND permission_id IN (SELECT id FROM public.permissions WHERE name IN ('check.perform', 'approval.decide', 'gate.confirm'));

-- Ensure ADMIN role has inventory.adjust
INSERT INTO public.role_permissions (role_id, permission_id)
SELECT r.id, p.id 
FROM public.roles r, public.permissions p
WHERE r.name = 'ADMIN' AND p.name = 'inventory.adjust'
AND NOT EXISTS (
    SELECT 1 FROM public.role_permissions rp WHERE rp.role_id = r.id AND rp.permission_id = p.id
);
