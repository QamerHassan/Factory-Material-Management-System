'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { checksApi } from '@/lib/checksApi';
import { InspectionHistory } from '@/types/checks';
import { RequestTypeBadge } from '@/components/common/RequestBadges';
import {
  History, Search, Filter, ChevronLeft, ChevronRight,
  Loader2, AlertCircle, CheckCircle2, XCircle, Calendar, X, Boxes,
} from 'lucide-react';

const fmt = (d: string) =>
  new Date(d).toLocaleString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' });

function ResultBadge({ result }: { result: 'ACCEPTED' | 'REJECTED' }) {
  const isAccepted = result === 'ACCEPTED';
  return (
    <span className={`inline-flex items-center gap-1 text-[10px] font-bold px-2 py-0.5 rounded-full border ${
      isAccepted ? 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30' : 'bg-rose-500/15 text-rose-300 border-rose-500/30'
    }`}>
      {isAccepted ? <CheckCircle2 className="w-3 h-3" /> : <XCircle className="w-3 h-3" />}
      {result}
    </span>
  );
}

export default function InspectionHistoryPage() {
  const [items, setItems] = useState<InspectionHistory[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [resultFilter, setResultFilter] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const pageSize = 20;

  const fetchHistory = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const data = await checksApi.getHistory({
        page,
        pageSize,
        result: resultFilter || undefined,
        from: from || undefined,
        to: to || undefined,
      });
      setItems(data.items);
      setTotal(data.totalCount);
    } catch (e: any) {
      setError(e.response?.data?.message || 'Failed to load inspection history.');
    } finally {
      setLoading(false);
    }
  }, [page, resultFilter, from, to]);

  useEffect(() => { fetchHistory(); }, [fetchHistory]);

  const totalPages = Math.ceil(total / pageSize);
  const clearFilters = () => { setResultFilter(''); setFrom(''); setTo(''); setPage(1); };
  const hasFilters = resultFilter || from || to;

  return (
    <AppShell
      allowedRoles={['CHECKER', 'ADMIN']}
      pageTitle="My Inspections"
      pageSubtitle="History of all physical checks you have completed"
    >
      <div className="space-y-5">
        {/* Header */}
        <div className="flex items-center justify-between">
          <p className="text-xs" style={{ color: 'var(--text-muted)' }}>
            {loading ? '…' : total} inspection{total !== 1 ? 's' : ''} completed
          </p>
        </div>

        {/* Filters */}
        <div className="p-4 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="flex items-center gap-2">
            <Filter className="w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
            <span className="text-xs font-semibold" style={{ color: 'var(--text-secondary)' }}>Filters</span>
            {hasFilters && (
              <button onClick={clearFilters} className="flex items-center gap-1 text-[11px] text-rose-500 hover:text-rose-400 ml-auto">
                <X className="w-3 h-3" /> Clear
              </button>
            )}
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <select
              value={resultFilter}
              onChange={(e) => { setResultFilter(e.target.value); setPage(1); }}
              className="px-3 py-2 rounded-xl text-xs focus:border-amber-500 outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            >
              <option value="">All Results</option>
              <option value="ACCEPTED">Accepted</option>
              <option value="REJECTED">Rejected</option>
            </select>
            <input
              type="date"
              value={from}
              onChange={(e) => { setFrom(e.target.value); setPage(1); }}
              className="px-3 py-2 rounded-xl text-xs focus:border-amber-500 outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
            <input
              type="date"
              value={to}
              onChange={(e) => { setTo(e.target.value); setPage(1); }}
              className="px-3 py-2 rounded-xl text-xs focus:border-amber-500 outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>
        </div>

        {/* Content */}
        {error ? (
          <div className="p-4 rounded-xl bg-rose-500/10 border border-rose-500/20 text-xs text-rose-600 dark:text-rose-300 flex items-center gap-2">
            <AlertCircle className="w-4 h-4 shrink-0" /> {error}
          </div>
        ) : loading ? (
          <div className="flex items-center justify-center py-20 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" /> Loading history…
          </div>
        ) : items.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-20 gap-4" style={{ color: 'var(--text-muted)' }}>
            <div className="p-6 rounded-2xl border border-dashed" style={{ background: 'var(--bg-elevated)', borderColor: 'var(--border-base)' }}>
              <Boxes className="w-12 h-12 opacity-30" />
            </div>
            <div className="text-center">
              <p className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>No inspections yet</p>
              <p className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>{hasFilters ? 'No results match your filters' : "You haven't completed any inspections"}</p>
            </div>
            <Link
              href="/checker/pending"
              className="text-xs text-amber-600 dark:text-amber-400 hover:underline underline-offset-2 transition-colors"
            >
              Go to Pending Queue →
            </Link>
          </div>
        ) : (
          <div className="space-y-2">
            {items.map((item) => (
              <div
                key={item.id}
                className="flex flex-col sm:flex-row sm:items-center gap-4 p-4 rounded-2xl"
                style={{
                  background: 'var(--bg-surface)',
                  border: '1px solid var(--border-base)',
                }}
              >
                {/* Left: type + number */}
                <div className="flex flex-col gap-1.5 sm:min-w-[160px]">
                  <RequestTypeBadge type={item.requestType} />
                  <span className="text-xs font-mono font-bold" style={{ color: 'var(--text-primary)' }}>{item.requestNo}</span>
                  <ResultBadge result={item.result} />
                </div>

                {/* Middle: requester + items */}
                <div className="flex-1 min-w-0 space-y-1 text-xs" style={{ color: 'var(--text-secondary)' }}>
                  <div>Requested by <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{item.requestedByName}</span></div>
                  <div>
                    <span style={{ color: 'var(--text-muted)' }}>{item.itemCount} material item{item.itemCount !== 1 ? 's' : ''}</span>
                  </div>
                  {item.remarks && (
                    <div className="italic truncate" style={{ color: 'var(--text-muted)' }}>"{item.remarks}"</div>
                  )}
                </div>

                {/* Right: date */}
                <div className="flex items-center gap-1.5 text-[11px] shrink-0" style={{ color: 'var(--text-muted)' }}>
                  <Calendar className="w-3 h-3" />
                  {fmt(item.checkedAt)}
                </div>
              </div>
            ))}
          </div>
        )}

        {/* Pagination */}
        {totalPages > 1 && (
          <div className="flex items-center justify-between pt-2">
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
