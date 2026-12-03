'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { requestsApi } from '@/lib/requestsApi';
import { MaterialRequest, RequestFilterParams, RequestStatus } from '@/types/requests';
import { RequestStatusBadge, RequestTypeBadge } from '@/components/common/RequestBadges';
import {
  Search, Filter, ChevronLeft, ChevronRight,
  FilePlus2, Loader2, AlertCircle, Calendar, X,
} from 'lucide-react';

const STATUSES: RequestStatus[] = [
  'DRAFT','SUBMITTED','PENDING_CHECK','REJECTED_CHECK','CHECKED',
  'PENDING_APPROVAL','REJECTED_APPROVAL','APPROVED','READY_FOR_GATE','COMPLETED','CANCELLED'
];

const fmt = (d: string) => new Date(d).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });

export default function MyRequestsPage() {
  const [requests, setRequests] = useState<MaterialRequest[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  // Filters
  const [search, setSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const pageSize = 15;

  const fetchRequests = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const filters: RequestFilterParams = {
        mine: true,
        page,
        pageSize,
        search: search || undefined,
        type: (typeFilter as any) || undefined,
        status: (statusFilter as any) || undefined,
        from: from || undefined,
        to: to || undefined,
      };
      const result = await requestsApi.getList(filters);
      setRequests(result.items);
      setTotal(result.totalCount);
    } catch (e: any) {
      setError(e.response?.data?.message || 'Failed to load requests.');
    } finally {
      setLoading(false);
    }
  }, [page, search, typeFilter, statusFilter, from, to]);

  useEffect(() => { fetchRequests(); }, [fetchRequests]);

  const totalPages = Math.ceil(total / pageSize);
  const clearFilters = () => { setSearch(''); setTypeFilter(''); setStatusFilter(''); setFrom(''); setTo(''); setPage(1); };

  return (
    <AppShell allowedRoles={['EMPLOYEE', 'ADMIN']} pageTitle="My Requests" pageSubtitle="Track all your material IN and OUT requests">
      <div className="space-y-5">
        {/* Header row */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <p className="text-xs" style={{ color: 'var(--text-muted)' }}>{total} request{total !== 1 ? 's' : ''} found</p>
          </div>
          <div className="flex gap-2">
            <Link
              href="/employee/requests/new?type=IN"
              className="flex items-center gap-1.5 px-3 py-2 rounded-xl bg-cyan-600 text-white text-xs font-bold hover:bg-cyan-500 transition-colors shadow-sm"
            >
              <FilePlus2 className="w-3.5 h-3.5" /> New IN
            </Link>
            <Link
              href="/employee/requests/new?type=OUT"
              className="flex items-center gap-1.5 px-3 py-2 rounded-xl bg-orange-600 text-white text-xs font-bold hover:bg-orange-500 transition-colors shadow-sm"
            >
              <FilePlus2 className="w-3.5 h-3.5" /> New OUT
            </Link>
          </div>
        </div>

        {/* Filters */}
        <div className="p-4 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="flex items-center gap-2">
            <Filter className="w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
            <span className="text-xs font-semibold" style={{ color: 'var(--text-secondary)' }}>Filters</span>
            {(search || typeFilter || statusFilter || from || to) && (
              <button onClick={clearFilters} className="flex items-center gap-1 text-[11px] text-rose-500 hover:text-rose-400 ml-auto">
                <X className="w-3 h-3" /> Clear
              </button>
            )}
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            <div className="relative">
              <Search className="absolute left-3 top-1/2 -translate-y-1/2 w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
              <input
                value={search}
                onChange={(e) => { setSearch(e.target.value); setPage(1); }}
                placeholder="Search by REQ-IN-000001…"
                className="w-full pl-9 pr-3 py-2 rounded-xl text-xs focus:border-cyan-500 outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--input-border)',
                  color: 'var(--input-text)',
                }}
              />
            </div>
            <select
              value={typeFilter}
              onChange={(e) => { setTypeFilter(e.target.value); setPage(1); }}
              className="px-3 py-2 rounded-xl text-xs focus:border-cyan-500 outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            >
              <option value="">All Types</option>
              <option value="IN">IN</option>
              <option value="OUT">OUT</option>
            </select>
            <select
              value={statusFilter}
              onChange={(e) => { setStatusFilter(e.target.value); setPage(1); }}
              className="px-3 py-2 rounded-xl text-xs focus:border-cyan-500 outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            >
              <option value="">All Statuses</option>
              {STATUSES.map((s) => <option key={s} value={s}>{s.replace(/_/g, ' ')}</option>)}
            </select>
            <div className="flex gap-2">
              <input type="date" value={from} onChange={(e) => { setFrom(e.target.value); setPage(1); }}
                className="flex-1 px-2 py-2 rounded-xl text-xs focus:border-cyan-500 outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--input-border)',
                  color: 'var(--input-text)',
                }}
              />
              <input type="date" value={to} onChange={(e) => { setTo(e.target.value); setPage(1); }}
                className="flex-1 px-2 py-2 rounded-xl text-xs focus:border-cyan-500 outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--input-border)',
                  color: 'var(--input-text)',
                }}
              />
            </div>
          </div>
        </div>

        {/* Content */}
        {error ? (
          <div className="p-4 rounded-xl bg-rose-500/10 border border-rose-500/20 text-xs text-rose-600 dark:text-rose-300 flex items-center gap-2">
            <AlertCircle className="w-4 h-4" /> {error}
          </div>
        ) : loading ? (
          <div className="flex items-center justify-center py-16 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" /> Loading requests…
          </div>
        ) : requests.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-16 gap-3" style={{ color: 'var(--text-muted)' }}>
            <FilePlus2 className="w-10 h-10 opacity-30" />
            <p className="text-sm font-medium">No requests found</p>
            <Link href="/employee/requests/new?type=IN" className="text-xs text-cyan-600 dark:text-cyan-400 hover:underline">
              Create your first request
            </Link>
          </div>
        ) : (
          <div className="space-y-2">
            {requests.map((req) => (
              <Link
                key={req.id}
                href={`/employee/requests/${req.id}`}
                className="flex items-center gap-4 p-4 rounded-2xl transition-all group hover:opacity-90"
                style={{
                  background: 'var(--bg-surface)',
                  border: '1px solid var(--border-base)',
                }}
              >
                {/* Left: type + no */}
                <div className="flex flex-col gap-1 min-w-[140px]">
                  <RequestTypeBadge type={req.requestType} />
                  <span className="text-xs font-mono font-bold mt-1" style={{ color: 'var(--text-primary)' }}>{req.requestNo}</span>
                </div>
                {/* Middle: status + details */}
                <div className="flex-1 min-w-0 hidden sm:block">
                  <RequestStatusBadge status={req.status} size="sm" />
                  <p className="text-xs mt-1 truncate" style={{ color: 'var(--text-secondary)' }}>
                    {req.supplierName || req.destination || req.reason || '—'}
                  </p>
                </div>
                {/* Right: date */}
                <div className="flex flex-col items-end gap-1 ml-auto shrink-0">
                  <div className="sm:hidden">
                    <RequestStatusBadge status={req.status} size="sm" />
                  </div>
                  <span className="text-[11px] flex items-center gap-1" style={{ color: 'var(--text-muted)' }}>
                    <Calendar className="w-3 h-3" />
                    {fmt(req.requestedAt)}
                  </span>
                  <span className="text-[10px] text-cyan-600 dark:text-cyan-400 group-hover:underline transition-colors">View →</span>
                </div>
              </Link>
            ))}
          </div>
        )}

        {/* Pagination */}
        {totalPages > 1 && (
          <div className="flex items-center justify-between py-2">
            <span className="text-xs" style={{ color: 'var(--text-muted)' }}>Page {page} of {totalPages}</span>
            <div className="flex gap-2">
              <button
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                disabled={page === 1}
                className="p-2 rounded-xl transition-colors disabled:opacity-30"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-secondary)',
                }}
              >
                <ChevronLeft className="w-4 h-4" />
              </button>
              <button
                onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                disabled={page === totalPages}
                className="p-2 rounded-xl transition-colors disabled:opacity-30"
                style={{
                  background: 'var(--bg-elevated)',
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
