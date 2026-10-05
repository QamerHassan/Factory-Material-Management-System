-- =============================================================================
-- Phase 3 Migration: number_sequences + request_status_history
-- Run: additive only, never drops existing columns/tables
-- =============================================================================

-- 1. number_sequences --------------------------------------------------------
CREATE TABLE IF NOT EXISTS public.number_sequences (
    name        VARCHAR(50)  NOT NULL,
    last_value  BIGINT       NOT NULL DEFAULT 0,
    updated_at  TIMESTAMPTZ  NOT NULL DEFAULT now(),
    CONSTRAINT pk_number_sequences PRIMARY KEY (name)
);

-- Seed the two counters (idempotent)
INSERT INTO public.number_sequences (name, last_value, updated_at)
VALUES ('REQ-IN', 0, now()), ('REQ-OUT', 0, now())
ON CONFLICT (name) DO NOTHING;

-- 2. request_status_history --------------------------------------------------
CREATE TABLE IF NOT EXISTS public.request_status_history (
    id           UUID         NOT NULL DEFAULT gen_random_uuid(),
    request_id   UUID         NOT NULL,
    from_status  VARCHAR(30),
    to_status    VARCHAR(30)  NOT NULL,
    changed_by   UUID,
    comment      VARCHAR(1000),
    changed_at   TIMESTAMPTZ  NOT NULL DEFAULT now(),
    CONSTRAINT pk_request_status_history PRIMARY KEY (id),
    CONSTRAINT fk_rsh_request  FOREIGN KEY (request_id) REFERENCES public.material_requests(id),
    CONSTRAINT fk_rsh_user     FOREIGN KEY (changed_by)  REFERENCES public.users(id) ON DELETE SET NULL,
    CONSTRAINT chk_rsh_to_status CHECK (to_status = ANY (ARRAY[
        'DRAFT','SUBMITTED','PENDING_CHECK','REJECTED_CHECK','CHECKED',
        'PENDING_APPROVAL','REJECTED_APPROVAL','APPROVED',
        'READY_FOR_GATE','COMPLETED','CANCELLED'
    ]))
);

CREATE INDEX IF NOT EXISTS idx_rsh_request ON public.request_status_history(request_id);
CREATE INDEX IF NOT EXISTS idx_rsh_changed_at ON public.request_status_history(changed_at);

-- 3. row_version on material_requests for optimistic concurrency ------------
--    Add xmin-based concurrency column only if it does not exist yet.
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE  table_schema = 'public'
          AND  table_name   = 'material_requests'
          AND  column_name  = 'row_version'
    ) THEN
        ALTER TABLE public.material_requests
            ADD COLUMN row_version INT NOT NULL DEFAULT 0;
    END IF;
END
$$;
