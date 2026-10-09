-- ═══════════════════════════════════════════════════════════════════════
-- Phase B1 Part 2: Extend chk_inspection_result to include QUARANTINE
-- Idempotent — safe to run multiple times.
-- ═══════════════════════════════════════════════════════════════════════

DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM   pg_constraint
        WHERE  conname    = 'chk_inspection_result'
          AND  conrelid   = 'inspections'::regclass
          AND  pg_get_constraintdef(oid) NOT LIKE '%QUARANTINE%'
    ) THEN
        ALTER TABLE inspections DROP CONSTRAINT IF EXISTS chk_inspection_result;
        ALTER TABLE inspections
            ADD CONSTRAINT chk_inspection_result CHECK (result IN (
                'ACCEPTED', 'REJECTED', 'QUARANTINE'
            ));
    END IF;
END;
$$;
