-- Phase 4: Indexes for inspection queries and pending queue performance
CREATE INDEX IF NOT EXISTS idx_inspections_checker_date ON public.inspections (checked_by, checked_at DESC);
CREATE INDEX IF NOT EXISTS idx_requests_submitted_at ON public.material_requests (submitted_at);
