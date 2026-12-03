'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { approvalsApi } from '@/lib/approvalsApi';
import { ApprovalHistoryItem } from '@/types/approvals';
import { RequestTypeBadge } from '@/components/common/RequestBadges';
import {
  History, Search, ChevronLeft, ChevronRight,
  Loader2, AlertCircle, ShieldCheck, XCircle, ArrowRight,
  X, CheckCircle2,
} from 'lucide-react';

const fmt = (d?: string) =>
  d ? new Date(d).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

export default function ApprovalHistoryPage() {
  const [items, setItems] = useState<ApprovalHistoryItem[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [search, setSearch] = useState('');
  const [actionFilter, setActionFilter] = useState('');
  const pageSize = 15;

  const fetchHistory = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const result = await approvalsApi.getHistory({
        page,
        pageSize,
        search: search || undefined,
        action: actionFilter || undefined,
      });
      setItems(result.items);
      setTotal(result.totalCount);
    } catch (e: any) {
      setError(e.response?.data?.message || 'Failed to load approval history.');
    } finally {
      setLoading(false);
    }
  }, [page, search, actionFilter]);

  useEffect(() => { fetchHistory(); }, [fetchHistory]);

  const totalPages = Math.ceil(total / pageSize);
  const clearFilters = () => { setSearch(''); setActionFilter(''); setPage(1); };
  const hasActiveFilters = search || actionFilter;

  return (
    <AppShell
      allowedRoles={['MANAGER', 'ADMIN']}
      pageTitle="Approval History"
      pageSubtitle="Audit record of manager authorization decisions"
    >
      <div className="space-y-6">
        {/* Header summary */}
        <div
          className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 p-5 rounded-2xl border"
          style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-base)' }}
        >
          <div>
            <h2 className="text-lg font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <History className="w-5 h-5" style={{ color: 'var(--color-success)' }} />
              Decisions Log
              <span
                className="text-xs px-2.5 py-0.5 rounded-full font-mono"
                style={{
                  background: 'var(--bg-elevated)',
                  color: 'var(--text-muted)',
                  border: '1px solid var(--border-base)',
                }}
              >
                {total} recorded
              </span>
            </h2>
            <p className="text-xs mt-0.5" style={{ color: 'var(--text-muted)' }}>
              All authorizations and rejections performed by managers are tracked here.
            </p>
          </div>

          <Link
            href="/manager/pending"
            className="flex items-center gap-1.5 px-4 py-2 rounded-xl text-xs font-semibold transition-colors min-h-[48px]"
            style={{
              background: 'var(--color-success-subtle)',
              color: 'var(--color-success)',
              border: '1px solid var(--color-success-border)',
            }}
          >
            Go to Pending Queue <ArrowRight className="w-3.5 h-3.5" />
          </Link>
        </div>

        {/* Filters */}
        <div className="flex flex-col sm:flex-row gap-3">
          <div className="relative flex-1">
            <Search className="absolute left-3.5 top-1/2 -translate-y-1/2 w-4 h-4" style={{ color: 'var(--text-muted)' }} />
            <input
              type="text"
              placeholder="Search by request #, requester, or remarks…"
              value={search}
              onChange={(e) => { setSearch(e.target.value); setPage(1); }}
              className="w-full pl-10 pr-4 py-2.5 rounded-xl text-xs focus:outline-none transition-colors min-h-[48px]"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>

          <div className="flex gap-2">
            <select
              value={actionFilter}
              onChange={(e) => { setActionFilter(e.target.value); setPage(1); }}
              className="px-3 py-2.5 rounded-xl text-xs focus:outline-none transition-colors min-h-[48px]"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            >
              <option value="">All Decisions</option>
              <option value="APPROVED">Authorized (APPROVED)</option>
              <option value="REJECTED">Rejected (REJECTED)</option>
            </select>

            {hasActiveFilters && (
              <button
                onClick={clearFilters}
                className="flex items-center gap-1.5 px-3 py-2.5 rounded-xl text-xs transition-colors min-h-[48px]"
                style={{
                  background: 'var(--bg-elevated)',
                  color: 'var(--text-secondary)',
                  border: '1px solid var(--border-base)',
                }}
              >
                <X className="w-3.5 h-3.5" /> Clear
              </button>
            )}
          </div>
        </div>

        {error && (
          <div
            className="p-4 rounded-xl text-xs flex items-center gap-2"
            style={{
              background: 'var(--color-danger-subtle)',
              border: '1px solid var(--color-danger-border)',
              color: 'var(--color-danger)',
            }}
          >
            <AlertCircle className="w-4 h-4 flex-shrink-0" /> {error}
          </div>
        )}

        {/* Content */}
        {loading && items.length === 0 ? (
          <div className="flex items-center justify-center py-20 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" /> Loading approval history…
          </div>
        ) : items.length === 0 ? (
          <div
            className="text-center py-16 p-8 rounded-2xl space-y-3"
            style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
          >
            <History className="w-12 h-12 mx-auto opacity-30" style={{ color: 'var(--text-muted)' }} />
            <h3 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>No Decisions Recorded</h3>
            <p className="text-xs max-w-sm mx-auto" style={{ color: 'var(--text-muted)' }}>
              {hasActiveFilters ? 'No records match your filters.' : 'Decisions will appear here once requests are approved or rejected.'}
            </p>
          </div>
        ) : (
          <>
            {/* Desktop Table */}
            <div className="hidden md:block rounded-2xl overflow-hidden" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="overflow-x-auto">
                <table className="w-full text-xs">
                  <thead>
                    <tr style={{ borderBottom: '1px solid var(--border-base)', background: 'var(--bg-elevated)', color: 'var(--text-muted)' }}>
                      <th className="py-3 px-4 font-semibold text-left">Request</th>
                      <th className="py-3 px-4 font-semibold text-left">Requester</th>
                      <th className="py-3 px-4 font-semibold text-left">Approver</th>
                      <th className="py-3 px-4 font-semibold text-left">Decision</th>
                      <th className="py-3 px-4 font-semibold text-left">Date &amp; Time</th>
                      <th className="py-3 px-4 font-semibold text-left">Remarks</th>
                      <th className="py-3 px-4 font-semibold text-right">View</th>
                    </tr>
                  </thead>
                  <tbody>
                    {items.map((r) => {
                      const isApproved = r.action === 'APPROVED';
                      return (
                        <tr
                          key={r.id}
                          className="transition-colors hover:opacity-80"
                          style={{ borderBottom: '1px solid var(--border-base)' }}
                        >
                          <td className="py-3.5 px-4">
                            <div className="flex items-center gap-2">
                              <RequestTypeBadge type={r.requestType} />
                              <span className="font-mono font-bold text-sm" style={{ color: 'var(--text-primary)' }}>{r.requestNo}</span>
                            </div>
                          </td>
                          <td className="py-3.5 px-4 font-medium" style={{ color: 'var(--text-secondary)' }}>
                            {r.requestedByName}
                          </td>
                          <td className="py-3.5 px-4" style={{ color: 'var(--text-muted)' }}>
                            {r.approvedByName}
                          </td>
                          <td className="py-3.5 px-4">
                            <span
                              className="inline-flex items-center gap-1 text-[11px] font-bold px-2.5 py-0.5 rounded-full border"
                              style={isApproved
                                ? { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' }
                                : { background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' }
                              }
                            >
                              {isApproved ? <CheckCircle2 className="w-3 h-3" /> : <XCircle className="w-3 h-3" />}
                              {r.action}
                            </span>
                          </td>
                          <td className="py-3.5 px-4 font-mono text-[11px]" style={{ color: 'var(--text-muted)' }}>
                            {fmt(r.createdAt)}
                          </td>
                          <td className="py-3.5 px-4 italic max-w-xs truncate" style={{ color: 'var(--text-secondary)' }}>
                            {r.remarks || '—'}
                          </td>
                          <td className="py-3.5 px-4 text-right">
                            <Link
                              href={`/manager/requests/${r.requestId}`}
                              className="text-xs underline font-semibold min-h-[48px] inline-flex items-center transition-colors"
                              style={{ color: 'var(--text-muted)' }}
                            >
                              Detail →
                            </Link>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </div>

            {/* Mobile Cards */}
            <div className="md:hidden space-y-3">
              {items.map((r) => {
                const isApproved = r.action === 'APPROVED';
                return (
                  <div
                    key={r.id}
                    className="p-4 rounded-2xl space-y-3"
                    style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
                  >
                    <div className="flex items-start justify-between">
                      <div className="flex items-center gap-2">
                        <RequestTypeBadge type={r.requestType} />
                        <span className="font-mono font-bold" style={{ color: 'var(--text-primary)' }}>{r.requestNo}</span>
                      </div>
                      <span
                        className="inline-flex items-center gap-1 text-[11px] font-bold px-2.5 py-0.5 rounded-full border"
                        style={isApproved
                          ? { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' }
                          : { background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' }
                        }
                      >
                        {isApproved ? <CheckCircle2 className="w-3 h-3" /> : <XCircle className="w-3 h-3" />}
                        {r.action}
                      </span>
                    </div>

                    <div className="space-y-1 text-xs" style={{ color: 'var(--text-muted)' }}>
                      <div><span style={{ color: 'var(--text-muted)' }}>Requester: </span>{r.requestedByName}</div>
                      <div><span style={{ color: 'var(--text-muted)' }}>Approver: </span>{r.approvedByName}</div>
                      <div><span style={{ color: 'var(--text-muted)' }}>Decided: </span>{fmt(r.createdAt)}</div>
                      {r.remarks && <div><span style={{ color: 'var(--text-muted)' }}>Remarks: </span>{r.remarks}</div>}
                    </div>

                    <div className="pt-2 flex justify-end" style={{ borderTop: '1px solid var(--border-base)' }}>
                      <Link
                        href={`/manager/requests/${r.requestId}`}
                        className="text-xs underline font-semibold py-1 min-h-[48px] inline-flex items-center transition-colors"
                        style={{ color: 'var(--text-secondary)' }}
                      >
                        View Full Request Detail →
                      </Link>
                    </div>
                  </div>
                );
              })}
            </div>

            {/* Pagination Controls */}
            {totalPages > 1 && (
              <div className="flex items-center justify-between pt-2">
                <span className="text-xs" style={{ color: 'var(--text-muted)' }}>
                  Showing {(page - 1) * pageSize + 1}–{Math.min(page * pageSize, total)} of {total}
                </span>
                <div className="flex gap-2">
                  <button
                    disabled={page <= 1}
                    onClick={() => setPage(page - 1)}
                    className="flex items-center gap-1 px-3 py-2 rounded-xl text-xs disabled:opacity-40 min-h-[48px] transition-colors"
                    style={{
                      background: 'var(--bg-surface)',
                      border: '1px solid var(--border-base)',
                      color: 'var(--text-muted)',
                    }}
                  >
                    <ChevronLeft className="w-4 h-4" /> Previous
                  </button>
                  <button
                    disabled={page >= totalPages}
                    onClick={() => setPage(page + 1)}
                    className="flex items-center gap-1 px-3 py-2 rounded-xl text-xs disabled:opacity-40 min-h-[48px] transition-colors"
                    style={{
                      background: 'var(--bg-surface)',
                      border: '1px solid var(--border-base)',
                      color: 'var(--text-muted)',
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
