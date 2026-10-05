-- Phase 5: Indexes for approval queries and manager queue performance
CREATE INDEX IF NOT EXISTS idx_approval_history_approver_date ON public.approval_history (approved_by, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_approval_history_request_id ON public.approval_history (request_id);
