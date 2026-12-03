'use client';

import React, { useEffect, useState, useCallback, useMemo } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { aiApi } from '@/lib/aiApi';
import { AiReorderSuggestionsResponse } from '@/types/ai';
import {
  Package,
  AlertCircle,
  AlertTriangle,
  RefreshCw,
  ArrowLeft,
  Search,
  PlusCircle,
  Info,
} from 'lucide-react';

export default function SuggestionsPage() {
  const [data, setData] = useState<AiReorderSuggestionsResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [priorityFilter, setPriorityFilter] = useState<string>('ALL');
  const [search, setSearch] = useState<string>('');

  const loadSuggestions = useCallback(async () => {
    try {
      const res = await aiApi.getReorderSuggestions();
      setData(res);
    } catch (err) {
      console.error('Failed to load reorder suggestions:', err);
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    loadSuggestions();
  }, [loadSuggestions]);

  const handleRefresh = () => {
    setRefreshing(true);
    loadSuggestions();
  };

  const suggestions = data?.suggestions || [];

  // Computed counts
  const criticalCount = suggestions.filter((s) => s.priority === 'CRITICAL').length;
  const highCount = suggestions.filter((s) => s.priority === 'HIGH').length;
  const mediumCount = suggestions.filter((s) => s.priority === 'MEDIUM').length;

  // Filtered items
  const filteredItems = useMemo(() => {
    return suggestions.filter((item) => {
      if (priorityFilter !== 'ALL' && item.priority !== priorityFilter) {
        return false;
      }
      if (search.trim()) {
        const query = search.toLowerCase();
        const matchesCode = (item.materialCode || '').toLowerCase().includes(query);
        const matchesName = (item.materialName || '').toLowerCase().includes(query);
        const matchesCat = (item.categoryName || '').toLowerCase().includes(query);
        if (!matchesCode && !matchesName && !matchesCat) return false;
      }
      return true;
    });
  }, [suggestions, priorityFilter, search]);

  const getPriorityBadge = (priority: string) => {
    switch (priority) {
      case 'CRITICAL':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-bold animate-pulse" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}>
            <AlertCircle className="w-3.5 h-3.5" /> CRITICAL
          </span>
        );
      case 'HIGH':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-semibold" style={{ background: 'var(--color-warning-subtle)', color: 'var(--color-warning)', border: '1px solid var(--color-warning-border)' }}>
            <AlertTriangle className="w-3.5 h-3.5" /> HIGH
          </span>
        );
      case 'MEDIUM':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-medium" style={{ background: 'rgba(234, 179, 8, 0.1)', color: '#ca8a04', border: '1px solid rgba(234, 179, 8, 0.25)' }}>
            MEDIUM
          </span>
        );
      default:
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-medium" style={{ background: 'var(--color-success-subtle)', color: 'var(--color-success)', border: '1px solid var(--color-success-border)' }}>
            LOW
          </span>
        );
    }
  };

  return (
    <AppShell allowedRoles={['ADMIN', 'MANAGER']}>
      <div className="space-y-6">
        {/* Breadcrumb */}
        <div className="flex items-center gap-2 text-sm" style={{ color: 'var(--text-secondary)' }}>
          <Link href="/admin/ai" className="hover:underline flex items-center gap-1 transition" style={{ color: 'var(--color-primary)' }}>
            <ArrowLeft className="w-4 h-4" /> AI Advisory
          </Link>
          <span>/</span>
          <span style={{ color: 'var(--text-primary)' }}>Reorder Suggestions</span>
        </div>

        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 border-b pb-5" style={{ borderColor: 'var(--border-base)' }}>
          <div>
            <h1 className="text-2xl font-bold tracking-tight flex items-center gap-3" style={{ color: 'var(--text-primary)' }}>
              <Package className="w-6 h-6 text-amber-500" />
              Smart Reorder Suggestions
            </h1>
            <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
              Pending-movement aware replenishment suggestions calculated per individual material unit.
            </p>
          </div>

          <div className="flex items-center gap-3">
            <button
              onClick={handleRefresh}
              disabled={refreshing}
              className="inline-flex items-center gap-2 px-3.5 py-2 text-sm font-medium rounded-lg transition"
              style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              <RefreshCw className={`w-4 h-4 ${refreshing ? 'animate-spin' : ''}`} />
              Recalculate
            </button>
          </div>
        </div>

        {/* Advisory Contract Callout */}
        <div className="p-4 rounded-xl text-xs flex items-start gap-3 shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <Info className="w-4 h-4 text-cyan-500 shrink-0 mt-0.5" />
          <div style={{ color: 'var(--text-secondary)' }}>
            <span className="font-semibold text-cyan-600 dark:text-cyan-300">Observation Rule: </span>
            Suggestions are calculated using Phase 7 <code>StockStatus.Compute()</code> and effective stock formula <code>(QuantityOnHand + PendingIn - PendingOut)</code>. No purchase orders or requests are automatically generated.
          </div>
        </div>

        {/* Metric Cards */}
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-4">
          <div
            onClick={() => setPriorityFilter('ALL')}
            className="p-4 rounded-xl cursor-pointer transition shadow-sm"
            style={{
              background: priorityFilter === 'ALL' ? 'var(--bg-elevated)' : 'var(--bg-surface)',
              border: `1px solid ${priorityFilter === 'ALL' ? 'var(--color-primary)' : 'var(--border-base)'}`,
            }}
          >
            <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Total Evaluated</div>
            <div className="text-2xl font-bold mt-1" style={{ color: 'var(--text-primary)' }}>
              {data?.totalMaterialsEvaluated ?? 0}
            </div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Materials Monitored</div>
          </div>

          <div
            onClick={() => setPriorityFilter('CRITICAL')}
            className="p-4 rounded-xl cursor-pointer transition shadow-sm"
            style={{
              background: priorityFilter === 'CRITICAL' ? 'var(--color-danger-subtle)' : 'var(--bg-surface)',
              border: `1px solid ${priorityFilter === 'CRITICAL' ? 'var(--color-danger)' : 'var(--border-base)'}`,
            }}
          >
            <div className="text-xs font-medium text-rose-500">Critical (Stockout)</div>
            <div className="text-2xl font-bold text-rose-500 mt-1">{criticalCount}</div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Effective Stock &le; 0</div>
          </div>

          <div
            onClick={() => setPriorityFilter('HIGH')}
            className="p-4 rounded-xl cursor-pointer transition shadow-sm"
            style={{
              background: priorityFilter === 'HIGH' ? 'var(--color-warning-subtle)' : 'var(--bg-surface)',
              border: `1px solid ${priorityFilter === 'HIGH' ? 'var(--color-warning)' : 'var(--border-base)'}`,
            }}
          >
            <div className="text-xs font-medium text-amber-500">High (Below Min)</div>
            <div className="text-2xl font-bold text-amber-500 mt-1">{highCount}</div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Below Min Stock</div>
          </div>

          <div
            onClick={() => setPriorityFilter('MEDIUM')}
            className="p-4 rounded-xl cursor-pointer transition shadow-sm"
            style={{
              background: priorityFilter === 'MEDIUM' ? 'rgba(234, 179, 8, 0.1)' : 'var(--bg-surface)',
              border: `1px solid ${priorityFilter === 'MEDIUM' ? '#eab308' : 'var(--border-base)'}`,
            }}
          >
            <div className="text-xs font-medium text-yellow-600 dark:text-yellow-400">Medium (Near Min)</div>
            <div className="text-2xl font-bold text-yellow-600 dark:text-yellow-400 mt-1">{mediumCount}</div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Within 15% of Min</div>
          </div>
        </div>

        {/* Filters and Search Bar */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 p-3 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="relative flex-1 max-w-md">
            <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
            <input
              type="text"
              placeholder="Search code, material, or category..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="w-full pl-9 pr-4 py-1.5 text-sm rounded-lg focus:outline-none"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>

          <div className="flex items-center gap-2">
            <span className="text-xs" style={{ color: 'var(--text-secondary)' }}>Priority:</span>
            <div className="flex items-center gap-1 p-1 rounded-lg" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
              {['ALL', 'CRITICAL', 'HIGH', 'MEDIUM', 'LOW'].map((p) => (
                <button
                  key={p}
                  onClick={() => setPriorityFilter(p)}
                  className="px-2.5 py-1 text-xs font-medium rounded-md transition"
                  style={
                    priorityFilter === p
                      ? { background: 'var(--bg-surface)', color: 'var(--text-primary)', fontWeight: 'bold', boxShadow: '0 1px 2px rgba(0,0,0,0.08)' }
                      : { color: 'var(--text-secondary)', background: 'transparent' }
                  }
                >
                  {p}
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Suggestions Table */}
        <div className="rounded-2xl overflow-hidden shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="text-xs uppercase sticky top-0" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderBottom: '1px solid var(--border-base)' }}>
                <tr>
                  <th className="px-4 py-3.5">Material</th>
                  <th className="px-4 py-3.5">Priority</th>
                  <th className="px-4 py-3.5">Stock on Hand</th>
                  <th className="px-4 py-3.5">Pending Moves</th>
                  <th className="px-4 py-3.5">Effective Stock</th>
                  <th className="px-4 py-3.5">Min / Max</th>
                  <th className="px-4 py-3.5">Suggested Reorder</th>
                  <th className="px-4 py-3.5">Reason / Status</th>
                  <th className="px-4 py-3.5 text-right">Action</th>
                </tr>
              </thead>
              <tbody className="divide-y" style={{ borderColor: 'var(--border-base)' }}>
                {filteredItems.map((item) => (
                  <tr key={item.materialId} className="transition" style={{ color: 'var(--text-secondary)' }}>
                    {/* Material */}
                    <td className="px-4 py-3">
                      <div className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.materialName}</div>
                      <div className="text-xs flex items-center gap-2" style={{ color: 'var(--text-muted)' }}>
                        <span className="font-mono text-cyan-600 dark:text-cyan-400">{item.materialCode}</span>
                        <span>&bull;</span>
                        <span>{item.categoryName}</span>
                      </div>
                    </td>

                    {/* Priority */}
                    <td className="px-4 py-3">{getPriorityBadge(item.priority)}</td>

                    {/* Stock on Hand */}
                    <td className="px-4 py-3 font-medium" style={{ color: 'var(--text-primary)' }}>
                      {item.quantityOnHand ?? 0} <span className="text-xs" style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                    </td>

                    {/* Pending Moves */}
                    <td className="px-4 py-3 text-xs space-y-0.5">
                      <div className="text-emerald-500 font-medium">
                        +{(item.pendingInQuantity ?? 0)} IN
                      </div>
                      <div className="text-rose-500 font-medium">
                        -{(item.pendingOutQuantity ?? 0)} OUT
                      </div>
                    </td>

                    {/* Effective Stock */}
                    <td className="px-4 py-3">
                      <div className={`font-semibold ${(item.effectiveStock ?? 0) <= (item.minimumStock ?? 0) ? 'text-rose-500' : ''}`} style={(item.effectiveStock ?? 0) > (item.minimumStock ?? 0) ? { color: 'var(--text-primary)' } : undefined}>
                        {(item.effectiveStock ?? 0).toFixed(2)}{' '}
                        <span className="text-xs font-normal" style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                      </div>
                    </td>

                    {/* Min / Max */}
                    <td className="px-4 py-3 text-xs" style={{ color: 'var(--text-secondary)' }}>
                      <div>Min: <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{item.minimumStock ?? 0}</span></div>
                      <div>Max: <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{item.maximumStock ?? 0}</span></div>
                    </td>

                    {/* Suggested Reorder */}
                    <td className="px-4 py-3">
                      <div className="text-base font-bold text-cyan-600 dark:text-cyan-400">
                        {(item.suggestedReorderQuantity ?? 0) > 0 ? (
                          <>
                            +{(item.suggestedReorderQuantity ?? 0).toFixed(2)}{' '}
                            <span className="text-xs font-normal" style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                          </>
                        ) : (
                          <span className="font-normal text-xs" style={{ color: 'var(--text-muted)' }}>Adequate</span>
                        )}
                      </div>
                    </td>

                    {/* Reason */}
                    <td className="px-4 py-3 max-w-xs">
                      <div className="text-xs truncate" style={{ color: 'var(--text-secondary)' }} title={item.reason}>
                        {item.reason}
                      </div>
                      {item.daysOfStockRemaining != null && (
                        <div className="text-[11px] mt-0.5" style={{ color: 'var(--text-muted)' }}>
                          ~{item.daysOfStockRemaining} days remaining
                        </div>
                      )}
                    </td>

                    {/* Action */}
                    <td className="px-4 py-3 text-right">
                      <Link
                        href={`/employee/requests/new?type=IN&materialId=${item.materialId}`}
                        className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-medium transition"
                        style={{ background: 'rgba(6, 182, 212, 0.1)', border: '1px solid rgba(6, 182, 212, 0.25)', color: 'var(--color-primary)' }}
                      >
                        <PlusCircle className="w-3.5 h-3.5" />
                        <span>Request IN</span>
                      </Link>
                    </td>
                  </tr>
                ))}

                {filteredItems.length === 0 && (
                  <tr>
                    <td colSpan={9} className="px-4 py-12 text-center" style={{ color: 'var(--text-muted)' }}>
                      {loading ? 'Evaluating inventory against thresholds...' : 'No reorder suggestions matching the selected filter.'}
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>

        {/* Footer info */}
        <div className="p-4 rounded-xl text-xs flex items-center justify-between shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
          <span>{data?.advisoryNote}</span>
          <span style={{ color: 'var(--text-muted)' }}>
            Generated: {data?.generatedAt ? new Date(data.generatedAt).toLocaleTimeString() : '-'}
          </span>
        </div>
      </div>
    </AppShell>
  );
}
