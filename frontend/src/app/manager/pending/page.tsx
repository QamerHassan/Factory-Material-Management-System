'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { approvalsApi } from '@/lib/approvalsApi';
import { PendingApproval } from '@/types/approvals';
import { RequestTypeBadge } from '@/components/common/RequestBadges';
import {
  FileCheck2, Search, Filter, ChevronLeft, ChevronRight,
  Loader2, AlertCircle, Clock, ArrowRight, X, Truck, User,
  Boxes, RefreshCw, AlertTriangle, CheckCircle2,
} from 'lucide-react';

const fmt = (d?: string) =>
  d ? new Date(d).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

function WaitBadge({ minutes }: { minutes: number }) {
  const color =
    minutes < 60  ? 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30' :
    minutes < 240 ? 'bg-amber-500/15 text-amber-300 border-amber-500/30' :
                    'bg-rose-500/15 text-rose-300 border-rose-500/30';
  return (
    <span className={`inline-flex items-center gap-1 text-[10px] font-semibold px-2 py-0.5 rounded-full border ${color}`}>
      <Clock className="w-3 h-3" />
      {minutes < 60 ? `${Math.round(minutes)}m` : `${Math.floor(minutes / 60)}h ${Math.round(minutes % 60)}m`}
    </span>
  );
}

export default function PendingApprovalsPage() {
  const [items, setItems] = useState<PendingApproval[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [search, setSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState('');
  const [varianceFilter, setVarianceFilter] = useState<string>('');
  const pageSize = 15;

  const fetchPending = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const result = await approvalsApi.getPending({
        page,
        pageSize,
        search: search || undefined,
        type: typeFilter || undefined,
        hasVariance: varianceFilter === 'variance' ? true : varianceFilter === 'no_variance' ? false : undefined,
      });
      setItems(result.items);
      setTotal(result.totalCount);
    } catch (e: any) {
      setError(e.response?.data?.message || 'Failed to load pending approvals.');
    } finally {
      setLoading(false);
    }
  }, [page, search, typeFilter, varianceFilter]);

  useEffect(() => {
    fetchPending();
    const interval = setInterval(fetchPending, 30000);
    return () => clearInterval(interval);
  }, [fetchPending]);

  const totalPages = Math.ceil(total / pageSize);
  const clearFilters = () => { setSearch(''); setTypeFilter(''); setVarianceFilter(''); setPage(1); };
  const hasActiveFilters = search || typeFilter || varianceFilter;

  return (
    <AppShell
      allowedRoles={['MANAGER', 'ADMIN']}
      pageTitle="Pending Approvals"
      pageSubtitle="Authorized authorization of verified transfers (FIFO order)"
    >
      <div className="space-y-6">
        {/* Header summary + controls */}
        <div className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 p-5 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div>
            <h2 className="text-lg font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <FileCheck2 className="w-5 h-5 text-emerald-500" />
              Authorization Queue
              <span className="text-xs px-2.5 py-0.5 rounded-full bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border border-emerald-500/20 font-mono font-bold">
                {total} waiting
              </span>
            </h2>
            <p className="text-xs mt-0.5" style={{ color: 'var(--text-secondary)' }}>
              Inspectors have verified physical quantities. Authorized requests auto-advance to gate passage.
            </p>
          </div>

          <button
            onClick={() => fetchPending()}
            disabled={loading}
            className="flex items-center gap-2 px-4 py-2 rounded-xl text-xs font-semibold transition-colors disabled:opacity-50 min-h-[48px]"
            style={{
              background: 'var(--bg-elevated)',
              border: '1px solid var(--border-base)',
              color: 'var(--text-primary)',
            }}
          >
            <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin text-emerald-500' : ''}`} />
            Refresh Queue
          </button>
        </div>

        {/* Filters */}
        <div className="flex flex-col sm:flex-row gap-3">
          <div className="relative flex-1">
            <Search className="absolute left-3.5 top-1/2 -translate-y-1/2 w-4 h-4" style={{ color: 'var(--text-muted)' }} />
            <input
              type="text"
              placeholder="Search by request #, requester, supplier, destination, or material…"
              value={search}
              onChange={(e) => { setSearch(e.target.value); setPage(1); }}
              className="w-full pl-10 pr-4 py-2.5 rounded-xl text-xs focus:outline-none focus:border-emerald-500/50 transition-colors min-h-[48px]"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>

          <div className="flex gap-2">
            <select
              value={typeFilter}
              onChange={(e) => { setTypeFilter(e.target.value); setPage(1); }}
              className="px-3 py-2.5 rounded-xl text-xs focus:outline-none focus:border-emerald-500/50 transition-colors min-h-[48px]"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            >
              <option value="">All Types (IN & OUT)</option>
              <option value="IN">IN (Incoming)</option>
              <option value="OUT">OUT (Outgoing)</option>
            </select>

            <select
              value={varianceFilter}
              onChange={(e) => { setVarianceFilter(e.target.value); setPage(1); }}
              className="px-3 py-2.5 rounded-xl text-xs focus:outline-none focus:border-emerald-500/50 transition-colors min-h-[48px]"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            >
              <option value="">All Variance Status</option>
              <option value="variance">Has Variance (Discrepancy)</option>
              <option value="no_variance">No Variance (Matched 100%)</option>
            </select>

            {hasActiveFilters && (
              <button
                onClick={clearFilters}
                className="flex items-center gap-1.5 px-3 py-2.5 rounded-xl text-xs transition-colors min-h-[48px]"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-secondary)',
                }}
              >
                <X className="w-3.5 h-3.5" /> Clear
              </button>
            )}
          </div>
        </div>

        {error && (
          <div className="p-4 rounded-xl bg-rose-500/10 border border-rose-500/20 text-rose-600 dark:text-rose-300 text-xs flex items-center gap-2">
            <AlertCircle className="w-4 h-4 flex-shrink-0" /> {error}
          </div>
        )}

        {/* Content list */}
        {loading && items.length === 0 ? (
          <div className="flex items-center justify-center py-20 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" /> Loading pending approvals…
          </div>
        ) : items.length === 0 ? (
          <div className="text-center py-16 p-8 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <CheckCircle2 className="w-12 h-12 text-emerald-500/40 mx-auto" />
            <h3 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>No Pending Approvals</h3>
            <p className="text-xs max-w-sm mx-auto" style={{ color: 'var(--text-secondary)' }}>
              {hasActiveFilters ? 'No requests match your current filters.' : 'All inspected requests have been authorized. Great job!'}
            </p>
            {hasActiveFilters && (
              <button
                onClick={clearFilters}
                className="px-4 py-2 rounded-xl text-xs transition-colors min-h-[48px]"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              >
                Clear Filters
              </button>
            )}
          </div>
        ) : (
          <>
            {/* Desktop Table View */}
            <div className="hidden md:block rounded-2xl overflow-hidden" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="overflow-x-auto">
                <table className="w-full text-xs">
                  <thead>
                    <tr className="border-b text-left" style={{ background: 'var(--bg-elevated)', borderColor: 'var(--border-base)', color: 'var(--text-muted)' }}>
                      <th className="py-3 px-4 font-semibold">Request</th>
                      <th className="py-3 px-4 font-semibold">Requester</th>
                      <th className="py-3 px-4 font-semibold">Logistics</th>
                      <th className="py-3 px-4 font-semibold">Inspected By</th>
                      <th className="py-3 px-4 font-semibold">Items & Variance</th>
                      <th className="py-3 px-4 font-semibold">Waiting Time</th>
                      <th className="py-3 px-4 font-semibold text-right">Action</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y" style={{ borderColor: 'var(--border-base)' }}>
                    {items.map((r) => (
                      <tr key={r.id} className="transition-colors hover:opacity-90" style={{ borderBottom: '1px solid var(--border-base)' }}>
                        <td className="py-3.5 px-4">
                          <div className="flex items-center gap-2">
                            <RequestTypeBadge type={r.requestType} />
                            <span className="font-mono font-bold text-sm" style={{ color: 'var(--text-primary)' }}>{r.requestNo}</span>
                          </div>
                        </td>
                        <td className="py-3.5 px-4 font-medium" style={{ color: 'var(--text-primary)' }}>
                          {r.requestedByName}
                        </td>
                        <td className="py-3.5 px-4" style={{ color: 'var(--text-secondary)' }}>
                          {r.supplierName || r.destination || '—'}
                        </td>
                        <td className="py-3.5 px-4" style={{ color: 'var(--text-secondary)' }}>
                          <div>{r.checkedByName || '—'}</div>
                          <div className="text-[10px]" style={{ color: 'var(--text-muted)' }}>{fmt(r.checkedAt)}</div>
                        </td>
                        <td className="py-3.5 px-4">
                          <div className="flex items-center gap-2">
                            <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{r.itemCount} items</span>
                            {r.hasVariance ? (
                              <span className="inline-flex items-center gap-1 text-[10px] font-bold px-2 py-0.5 rounded-full bg-amber-500/15 text-amber-600 dark:text-amber-300 border border-amber-500/30">
                                <AlertTriangle className="w-3 h-3" />
                                Δ {r.totalVarianceQty}
                              </span>
                            ) : (
                              <span className="text-[10px] font-semibold px-2 py-0.5 rounded-full" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
                                Matched
                              </span>
                            )}
                          </div>
                        </td>
                        <td className="py-3.5 px-4">
                          <WaitBadge minutes={r.waitingMinutes} />
                        </td>
                        <td className="py-3.5 px-4 text-right">
                          <Link
                            href={`/manager/pending/${r.id}`}
                            className="inline-flex items-center gap-1 px-4 py-2 rounded-xl bg-emerald-500/15 hover:bg-emerald-500/25 text-emerald-600 dark:text-emerald-300 border border-emerald-500/30 font-bold text-xs transition-colors min-h-[48px]"
                          >
                            Review & Decide <ArrowRight className="w-3.5 h-3.5" />
                          </Link>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            {/* Mobile Cards View */}
            <div className="md:hidden space-y-3">
              {items.map((r) => (
                <div key={r.id} className="p-4 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                  <div className="flex items-start justify-between">
                    <div className="flex items-center gap-2">
                      <RequestTypeBadge type={r.requestType} />
                      <span className="font-mono font-bold text-sm" style={{ color: 'var(--text-primary)' }}>{r.requestNo}</span>
                    </div>
                    <WaitBadge minutes={r.waitingMinutes} />
                  </div>

                  <div className="grid grid-cols-2 gap-2 text-xs">
                    <div>
                      <span style={{ color: 'var(--text-muted)' }}>Requester: </span>
                      <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{r.requestedByName}</span>
                    </div>
                    <div>
                      <span style={{ color: 'var(--text-muted)' }}>Inspector: </span>
                      <span style={{ color: 'var(--text-secondary)' }}>{r.checkedByName || '—'}</span>
                    </div>
                    <div>
                      <span style={{ color: 'var(--text-muted)' }}>Items: </span>
                      <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{r.itemCount}</span>
                    </div>
                    <div>
                      {r.hasVariance ? (
                        <span className="inline-flex items-center gap-1 text-[10px] font-bold px-2 py-0.5 rounded-full bg-amber-500/15 text-amber-600 dark:text-amber-300 border border-amber-500/30">
                          <AlertTriangle className="w-3 h-3" /> Variance
                        </span>
                      ) : (
                        <span className="text-[10px] font-semibold px-2 py-0.5 rounded-full" style={{ background: 'var(--bg-elevated)', color: 'var(--text-muted)' }}>
                          Matched
                        </span>
                      )}
                    </div>
                  </div>

                  <div className="pt-2 border-t flex justify-end" style={{ borderColor: 'var(--border-base)' }}>
                    <Link
                      href={`/manager/pending/${r.id}`}
                      className="w-full flex items-center justify-center gap-2 py-2.5 rounded-xl bg-emerald-500/15 hover:bg-emerald-500/25 text-emerald-600 dark:text-emerald-300 border border-emerald-500/30 font-bold text-xs transition-colors min-h-[48px]"
                    >
                      Review & Decide <ArrowRight className="w-3.5 h-3.5" />
                    </Link>
                  </div>
                </div>
              ))}
            </div>

            {/* Pagination Controls */}
            {totalPages > 1 && (
              <div className="flex items-center justify-between pt-2">
                <span className="text-xs" style={{ color: 'var(--text-muted)' }}>
                  Showing {(page - 1) * pageSize + 1}–{Math.min(page * pageSize, total)} of {total} pending
                </span>
                <div className="flex gap-2">
                  <button
                    disabled={page <= 1}
                    onClick={() => setPage(page - 1)}
                    className="flex items-center gap-1 px-3 py-2 rounded-xl text-xs disabled:opacity-40 min-h-[48px]"
                    style={{
                      background: 'var(--bg-elevated)',
                      border: '1px solid var(--border-base)',
                      color: 'var(--text-secondary)',
                    }}
                  >
                    <ChevronLeft className="w-4 h-4" /> Previous
                  </button>
                  <button
                    disabled={page >= totalPages}
                    onClick={() => setPage(page + 1)}
                    className="flex items-center gap-1 px-3 py-2 rounded-xl text-xs disabled:opacity-40 min-h-[48px]"
                    style={{
                      background: 'var(--bg-elevated)',
                      border: '1px solid var(--border-base)',
                      color: 'var(--text-secondary)',
                    }}
                  >
                    Next <ChevronRight className="w-4 h-4" />
                  </button>
                </div>
              </div>
            )}
          </>
        )}
      </div>
    </AppShell>
  );
}
