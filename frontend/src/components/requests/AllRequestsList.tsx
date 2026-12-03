'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { requestsApi } from '@/lib/requestsApi';
import { MaterialRequest, RequestFilterParams, RequestStatus } from '@/types/requests';
import { RequestStatusBadge, RequestTypeBadge } from '@/components/common/RequestBadges';
import {
  Search, Filter, ChevronLeft, ChevronRight, Loader2, AlertCircle, Calendar, X,
} from 'lucide-react';

const STATUSES: RequestStatus[] = [
  'DRAFT','SUBMITTED','PENDING_CHECK','REJECTED_CHECK','CHECKED',
  'PENDING_APPROVAL','REJECTED_APPROVAL','APPROVED','READY_FOR_GATE','COMPLETED','CANCELLED'
];

const fmt = (d: string) => new Date(d).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });

interface AllRequestsListProps {
  /** If provided, only this user's requests are shown */
  allowedRoles: string[];
  pageTitle?: string;
  pageSubtitle?: string;
  detailBasePath?: string; // e.g. '/manager/requests' or '/admin/requests'
}

export function AllRequestsList({
  allowedRoles,
  pageTitle = 'All Requests',
  pageSubtitle = 'View all material requests across the factory',
  detailBasePath = '/manager/requests',
}: AllRequestsListProps) {
  const [requests, setRequests] = useState<MaterialRequest[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [search, setSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const pageSize = 20;

  const fetchRequests = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const filters: RequestFilterParams = {
        page, pageSize,
        search: search || undefined,
        type: (typeFilter as any) || undefined,
        status: (statusFilter as any) || undefined,
      };
      const result = await requestsApi.getList(filters);
      setRequests(result.items);
      setTotal(result.totalCount);
    } catch (e: any) {
      setError(e.response?.data?.message || 'Failed to load requests.');
    } finally {
      setLoading(false);
    }
  }, [page, search, typeFilter, statusFilter]);

  useEffect(() => { fetchRequests(); }, [fetchRequests]);

  const totalPages = Math.ceil(total / pageSize);

  return (
    <AppShell allowedRoles={allowedRoles} pageTitle={pageTitle} pageSubtitle={pageSubtitle}>
      <div className="space-y-5">
        <div className="flex items-center justify-between">
          <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>{total} total requests</p>
        </div>

        {/* Filters */}
        <div
          className="p-4 rounded-2xl space-y-3"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <div className="relative">
              <Search className="absolute left-3 top-1/2 -translate-y-1/2 w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
              <input
                value={search}
                onChange={(e) => { setSearch(e.target.value); setPage(1); }}
                placeholder="Search by request no…"
                className="w-full pl-9 pr-3 py-2 rounded-xl text-xs outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              />
            </div>
            <select
              value={typeFilter}
              onChange={(e) => { setTypeFilter(e.target.value); setPage(1); }}
              className="px-3 py-2 rounded-xl text-xs outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-primary)',
              }}
            >
              <option value="">All Types</option>
              <option value="IN">IN</option>
              <option value="OUT">OUT</option>
            </select>
            <select
              value={statusFilter}
              onChange={(e) => { setStatusFilter(e.target.value); setPage(1); }}
              className="px-3 py-2 rounded-xl text-xs outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-primary)',
              }}
            >
              <option value="">All Statuses</option>
              {STATUSES.map((s) => <option key={s} value={s}>{s.replace(/_/g, ' ')}</option>)}
            </select>
          </div>
        </div>

        {error ? (
          <div
            className="p-4 rounded-xl text-xs flex items-center gap-2"
            style={{
              background: 'rgba(244, 63, 94, 0.1)',
              border: '1px solid rgba(244, 63, 94, 0.25)',
              color: 'var(--color-danger)',
            }}
          >
            <AlertCircle className="w-4 h-4" /> {error}
          </div>
        ) : loading ? (
          <div className="flex items-center justify-center py-16 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" /> Loading…
          </div>
        ) : requests.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-16 gap-2" style={{ color: 'var(--text-muted)' }}>
            <p className="text-sm font-medium">No requests found</p>
          </div>
        ) : (
          <div className="space-y-2">
            {requests.map((req) => (
              <Link
                key={req.id}
                href={`${detailBasePath}/${req.id}`}
                className="flex items-center gap-4 p-4 rounded-2xl transition-all group"
                style={{
                  background: 'var(--bg-surface)',
                  border: '1px solid var(--border-base)',
                }}
                onMouseEnter={(e) => {
                  (e.currentTarget as HTMLElement).style.backgroundColor = 'var(--bg-elevated)';
                }}
                onMouseLeave={(e) => {
                  (e.currentTarget as HTMLElement).style.backgroundColor = 'var(--bg-surface)';
                }}
              >
                <div className="flex flex-col gap-1 min-w-[150px]">
                  <RequestTypeBadge type={req.requestType} />
                  <span className="text-xs font-mono font-bold mt-1" style={{ color: 'var(--text-primary)' }}>{req.requestNo}</span>
                </div>
                <div className="flex-1 min-w-0 hidden sm:block">
                  <RequestStatusBadge status={req.status} size="sm" />
                  <p className="text-xs mt-1 truncate" style={{ color: 'var(--text-secondary)' }}>
                    By {req.requestedByName} · {req.supplierName || req.destination || req.reason || '—'}
                  </p>
                </div>
                <div className="flex flex-col items-end gap-1 ml-auto shrink-0">
                  <div className="sm:hidden"><RequestStatusBadge status={req.status} size="sm" /></div>
                  <span className="text-[11px] flex items-center gap-1" style={{ color: 'var(--text-muted)' }}>
                    <Calendar className="w-3 h-3" /> {fmt(req.requestedAt)}
                  </span>
                  <span className="text-[10px] group-hover:text-[var(--color-primary)] transition-colors" style={{ color: 'var(--text-muted)' }}>View →</span>
                </div>
              </Link>
            ))}
          </div>
        )}

        {totalPages > 1 && (
          <div className="flex items-center justify-between py-2">
            <span className="text-xs" style={{ color: 'var(--text-secondary)' }}>Page {page} of {totalPages}</span>
            <div className="flex gap-2">
              <button
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                disabled={page === 1}
                className="p-2 rounded-xl border transition-colors disabled:opacity-30"
                style={{
                  background: 'var(--bg-surface)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-secondary)',
                }}
              >
                <ChevronLeft className="w-4 h-4" />
              </button>
              <button
                onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                disabled={page === totalPages}
                className="p-2 rounded-xl border transition-colors disabled:opacity-30"
                style={{
                  background: 'var(--bg-surface)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-secondary)',
                }}
              >
                <ChevronRight className="w-4 h-4" />
              </button>
            </div>
          </div>
        )}
      </div>
    </AppShell>
  );
}
