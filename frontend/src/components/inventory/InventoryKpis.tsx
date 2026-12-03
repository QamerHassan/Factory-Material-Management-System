'use client';

import React, { useEffect, useState } from 'react';
import { InventorySummary } from '@/types/inventory';
import { inventoryApi } from '@/lib/inventoryApi';
import {
  PackageCheck,
  AlertTriangle,
  AlertOctagon,
  TrendingUp,
  ArrowDownLeft,
  ArrowUpRight,
} from 'lucide-react';

interface Props {
  onSummaryLoaded?: (summary: InventorySummary) => void;
}

export default function InventoryKpis({ onSummaryLoaded }: Props) {
  const [summary, setSummary] = useState<InventorySummary | null>(null);
  const [loading, setLoading] = useState(true);

  const loadSummary = async () => {
    try {
      const s = await inventoryApi.getSummary();
      setSummary(s);
      if (onSummaryLoaded) onSummaryLoaded(s);
    } catch (err) {
      console.error('Failed to load inventory summary:', err);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadSummary();
  }, []);

  if (loading) {
    return (
      <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-3">
        {[...Array(6)].map((_, i) => (
          <div key={i} className="h-24 rounded-xl animate-pulse" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }} />
        ))}
      </div>
    );
  }

  if (!summary) return null;

  return (
    <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-3">
      {/* Active Materials */}
      <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex items-center justify-between">
          <span className="text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>Total Materials</span>
          <PackageCheck className="w-4 h-4 text-emerald-500" />
        </div>
        <div className="mt-2 text-2xl font-bold font-mono" style={{ color: 'var(--text-primary)' }}>
          {summary.activeMaterialsCount}
        </div>
        <div className="mt-0.5 text-[11px]" style={{ color: 'var(--text-muted)' }}>Active in catalog</div>
      </div>

      {/* Low Stock */}
      <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex items-center justify-between">
          <span className="text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>Low Stock</span>
          <AlertTriangle className="w-4 h-4 text-amber-500" />
        </div>
        <div className="mt-2 text-2xl font-bold font-mono text-amber-500">
          {summary.lowStockCount}
        </div>
        <div className="mt-0.5 text-[11px] text-amber-600 dark:text-amber-400">Below minimum threshold</div>
      </div>

      {/* Out of Stock */}
      <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex items-center justify-between">
          <span className="text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>Out of Stock</span>
          <AlertOctagon className="w-4 h-4 text-rose-500" />
        </div>
        <div className="mt-2 text-2xl font-bold font-mono text-rose-500">
          {summary.outOfStockCount}
        </div>
        <div className="mt-0.5 text-[11px] text-rose-600 dark:text-rose-400">Zero balance items</div>
      </div>

      {/* Overstock */}
      <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex items-center justify-between">
          <span className="text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>Overstock</span>
          <TrendingUp className="w-4 h-4 text-sky-500" />
        </div>
        <div className="mt-2 text-2xl font-bold font-mono text-sky-500">
          {summary.overstockCount}
        </div>
        <div className="mt-0.5 text-[11px]" style={{ color: 'var(--text-muted)' }}>Above maximum threshold</div>
      </div>

      {/* Today In */}
      <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex items-center justify-between">
          <span className="text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>Today Receipts</span>
          <ArrowDownLeft className="w-4 h-4 text-emerald-500" />
        </div>
        <div className="mt-2 text-2xl font-bold font-mono text-emerald-500">
          {summary.movementsTodayInCount}
        </div>
        <div className="mt-0.5 text-[11px]" style={{ color: 'var(--text-muted)' }}>Inbound movements</div>
      </div>

      {/* Today Out */}
      <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex items-center justify-between">
          <span className="text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>Today Issues</span>
          <ArrowUpRight className="w-4 h-4 text-indigo-500" />
        </div>
        <div className="mt-2 text-2xl font-bold font-mono text-indigo-500">
          {summary.movementsTodayOutCount}
        </div>
        <div className="mt-0.5 text-[11px]" style={{ color: 'var(--text-muted)' }}>Outbound dispatches</div>
      </div>
    </div>
  );
}
