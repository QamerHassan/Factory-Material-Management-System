'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { checksApi } from '@/lib/checksApi';
import { PendingCheck } from '@/types/checks';
import { RequestTypeBadge } from '@/components/common/RequestBadges';
import {
  ClipboardCheck, Search, Filter, ChevronLeft, ChevronRight,
  Loader2, AlertCircle, Clock, ArrowRight, X, Truck, User,
  Package, Boxes,
} from 'lucide-react';

const fmt = (d?: string) =>
  d ? new Date(d).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

function WaitBadge({ minutes }: { minutes: number }) {
  const color =
    minutes < 30  ? 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30' :
    minutes < 120 ? 'bg-amber-500/15 text-amber-300 border-amber-500/30' :
                    'bg-rose-500/15 text-rose-300 border-rose-500/30';
  return (
    <span className={`inline-flex items-center gap-1 text-[10px] font-semibold px-2 py-0.5 rounded-full border ${color}`}>
      <Clock className="w-3 h-3" />
      {minutes < 60 ? `${minutes}m` : `${Math.floor(minutes / 60)}h ${minutes % 60}m`}
    </span>
  );
}

export default function PendingChecksPage() {
  const [items, setItems] = useState<PendingCheck[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [search, setSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState('');
  const pageSize = 15;

  const fetchPending = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const result = await checksApi.getPending({
        page,
        pageSize,
        search: search || undefined,
        type: typeFilter || undefined,
      });
      setItems(result.items);
      setTotal(result.totalCount);
    } catch (e: any) {
      setError(e.response?.data?.message || 'Failed to load pending checks.');
    } finally {
      setLoading(false);
    }
  }, [page, search, typeFilter]);

  useEffect(() => {
    fetchPending();
    const interval = setInterval(() => {
      fetchPending();
    }, 30000);
    return () => clearInterval(interval);
  }, [fetchPending]);

  const totalPages = Math.ceil(total / pageSize);
  const clearFilters = () => { setSearch(''); setTypeFilter(''); setPage(1); };
  const hasFilters = search || typeFilter;

  return (
    <AppShell
      allowedRoles={['CHECKER', 'ADMIN']}
      pageTitle="Pending Checks"
      pageSubtitle="Material requests awaiting physical inspection"
    >
      <div className="space-y-5">
        {/* Header */}
        <div className="flex items-center justify-between">
          <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>
            {loading ? '…' : total} request{total !== 1 ? 's' : ''} awaiting inspection
          </p>
          <button
            onClick={fetchPending}
            className="flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs transition-all"
            style={{
              background: 'var(--bg-surface)',
              border: '1px solid var(--border-base)',
              color: 'var(--text-primary)',
            }}
          >
            <ClipboardCheck className="w-3.5 h-3.5" />
            Refresh
          </button>
        </div>

        {/* Filters */}
        <div
          className="p-4 rounded-2xl space-y-3"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          <div className="flex items-center gap-2">
            <Filter className="w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
            <span className="text-xs font-semibold" style={{ color: 'var(--text-secondary)' }}>Filters</span>
            {hasFilters && (
              <button
                onClick={clearFilters}
                className="flex items-center gap-1 text-[11px] ml-auto transition-colors"
                style={{ color: 'var(--color-danger)' }}
              >
                <X className="w-3 h-3" /> Clear
              </button>
            )}
          </div>
          <div className="flex flex-col sm:flex-row gap-3">
            <div className="relative flex-1">
              <Search className="absolute left-3 top-1/2 -translate-y-1/2 w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
              <input
                value={search}
                onChange={(e) => { setSearch(e.target.value); setPage(1); }}
                placeholder="Search by REQ-IN-000001 or supplier…"
                className="w-full pl-9 pr-3 py-2 rounded-xl text-xs outline-none transition-colors"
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
              <option value="IN">IN (Receiving)</option>
              <option value="OUT">OUT (Dispatch)</option>
            </select>
          </div>
        </div>

        {/* Content */}
        {error ? (
          <div
            className="p-4 rounded-xl text-xs flex items-center gap-2"
            style={{
              background: 'rgba(244, 63, 94, 0.1)',
              border: '1px solid rgba(244, 63, 94, 0.25)',
              color: 'var(--color-danger)',
            }}
          >
            <AlertCircle className="w-4 h-4 shrink-0" /> {error}
          </div>
        ) : loading ? (
          <div className="flex items-center justify-center py-20 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" /> Loading inspection queue…
          </div>
        ) : items.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-20 gap-4" style={{ color: 'var(--text-muted)' }}>
            <div
              className="p-6 rounded-2xl border border-dashed"
              style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-base)' }}
            >
              <Boxes className="w-12 h-12 opacity-30" />
            </div>
            <div className="text-center">
              <p className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Queue is clear</p>
              <p className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>No pending inspections{hasFilters ? ' matching your filters' : ' at this time'}</p>
            </div>
          </div>
        ) : (
          <div className="space-y-2">
            {items.map((item) => (
              <Link
                key={item.id}
                href={`/checker/pending/${item.id}`}
                className="flex flex-col sm:flex-row sm:items-center gap-4 p-4 rounded-2xl transition-all group"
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
                {/* Left: type + number */}
                <div className="flex flex-col gap-1.5 sm:min-w-[160px]">
                  <RequestTypeBadge type={item.requestType} />
                  <span className="text-xs font-mono font-bold" style={{ color: 'var(--text-primary)' }}>{item.requestNo}</span>
                  <WaitBadge minutes={item.waitingMinutes} />
                </div>

                {/* Middle: details */}
                <div className="flex-1 min-w-0 space-y-1">
                  <div className="flex items-center gap-2 text-xs" style={{ color: 'var(--text-secondary)' }}>
                    <User className="w-3 h-3 shrink-0" />
                    <span className="truncate">Requested by <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{item.requestedByName}</span></span>
                  </div>
                  {item.supplierName && (
                    <div className="flex items-center gap-2 text-xs" style={{ color: 'var(--text-secondary)' }}>
                      <Package className="w-3 h-3 shrink-0" />
                      <span className="truncate">Supplier: <span style={{ color: 'var(--text-primary)' }}>{item.supplierName}</span></span>
                    </div>
                  )}
                  {item.vehicleNumber && (
                    <div className="flex items-center gap-2 text-xs" style={{ color: 'var(--text-secondary)' }}>
                      <Truck className="w-3 h-3 shrink-0" />
                      <span>{item.vehicleNumber}{item.driverName ? ` · ${item.driverName}` : ''}</span>
                    </div>
                  )}
                  {item.destination && (
                    <div className="text-xs truncate" style={{ color: 'var(--text-secondary)' }}>
                      Destination: <span style={{ color: 'var(--text-primary)' }}>{item.destination}</span>
                    </div>
                  )}
                </div>

                {/* Right: items count + CTA */}
                <div className="flex sm:flex-col items-center sm:items-end gap-3 sm:gap-2 ml-auto shrink-0">
                  <span className="text-xs" style={{ color: 'var(--text-muted)' }}>
                    <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.itemCount}</span> item{item.itemCount !== 1 ? 's' : ''}
                  </span>
                  {item.submittedAt && (
                    <span className="text-[10px] hidden sm:block" style={{ color: 'var(--text-muted)' }}>
                      {fmt(item.submittedAt)}
                    </span>
                  )}
                  <span className="flex items-center gap-1 text-xs font-semibold text-amber-500 group-hover:text-amber-400 transition-colors">
                    Inspect <ArrowRight className="w-3 h-3" />
                  </span>
                </div>
              </Link>
            ))}
          </div>
        )}

        {/* Pagination */}
        {totalPages > 1 && (
          <div className="flex items-center justify-between pt-2">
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
