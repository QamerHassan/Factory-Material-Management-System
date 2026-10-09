-- ═══════════════════════════════════════════════════════════════════════
-- Phase B2 Part 3: Extend chk_request_status to include EXPIRED
-- Idempotent — safe to run multiple times.
-- ═══════════════════════════════════════════════════════════════════════

-- The base schema chk_request_status was created before the EXPIRED status
-- was introduced. This migration extends the allowed values to include it.
-- PENDING_CHECK is also added defensively.
DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM   pg_constraint
        WHERE  conname    = 'chk_request_status'
          AND  conrelid   = 'material_requests'::regclass
          AND  pg_get_constraintdef(oid) NOT LIKE '%EXPIRED%'
    ) THEN
        ALTER TABLE material_requests DROP CONSTRAINT IF EXISTS chk_request_status;
        ALTER TABLE material_requests
            ADD CONSTRAINT chk_request_status CHECK (status IN (
                'DRAFT','SUBMITTED','PENDING_CHECK','REJECTED_CHECK',
                'CHECKED','PENDING_APPROVAL','REJECTED_APPROVAL',
                'APPROVED','READY_FOR_GATE','COMPLETED','CANCELLED','EXPIRED'
            ));
    END IF;

    IF EXISTS (
        SELECT 1
        FROM   pg_constraint
        WHERE  conname    = 'chk_rsh_to_status'
          AND  conrelid   = 'request_status_history'::regclass
          AND  pg_get_constraintdef(oid) NOT LIKE '%EXPIRED%'
    ) THEN
        ALTER TABLE request_status_history DROP CONSTRAINT IF EXISTS chk_rsh_to_status;
        ALTER TABLE request_status_history
            ADD CONSTRAINT chk_rsh_to_status CHECK (to_status = ANY (ARRAY[
                'DRAFT','SUBMITTED','PENDING_CHECK','REJECTED_CHECK','CHECKED',
                'PENDING_APPROVAL','REJECTED_APPROVAL','APPROVED',
                'READY_FOR_GATE','COMPLETED','CANCELLED','EXPIRED'
            ]));
    END IF;
END;
$$;