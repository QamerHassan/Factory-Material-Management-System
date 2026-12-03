'use client';

import React, { useState, useEffect, useCallback } from 'react';
import Link from 'next/link';
import { GlobalTransactionResult } from '@/types/inventory';
import { inventoryApi } from '@/lib/inventoryApi';
import { masterDataApi } from '@/lib/masterDataApi';
import {
  FileText,
  Search,
  Filter,
  RefreshCw,
  ChevronLeft,
  ChevronRight,
  Layers,
  RotateCcw,
} from 'lucide-react';

interface Props {
  role: 'Admin' | 'Manager';
  baseInventoryUrl: string;
}

export default function GlobalLedgerView({ role, baseInventoryUrl }: Props) {
  const [data, setData] = useState<GlobalTransactionResult>({
    items: [],
    totalCount: 0,
    page: 1,
    pageSize: 25,
    totalPages: 0,
    inCount: 0,
    outCount: 0,
    adjustmentCount: 0,
    unitTotals: [],
  });
  const [loading, setLoading] = useState(true);
  const [categories, setCategories] = useState<{ id: string; name: string }[]>([]);

  // Filter state
  const [requestNo, setRequestNo] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [type, setType] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  useEffect(() => {
    masterDataApi.lookups.getCategories().then((res) => {
      if (Array.isArray(res)) setCategories(res);
      else if (res && (res as any).items) setCategories((res as any).items);
    }).catch(() => {});
  }, []);

  const loadTransactions = useCallback(async () => {
    setLoading(true);
    try {
      const res = await inventoryApi.getGlobalTransactions({
        requestNo: requestNo.trim() || undefined,
        categoryId: categoryId || undefined,
        type: type || undefined,
        from: from ? new Date(from).toISOString() : undefined,
        to: to ? new Date(to + 'T23:59:59.999Z').toISOString() : undefined,
        page,
        pageSize,
      });
      setData(res);
    } catch (err) {
      console.error('Failed to load global transactions:', err);
    } finally {
      setLoading(false);
    }
  }, [requestNo, categoryId, type, from, to, page, pageSize]);

  useEffect(() => {
    loadTransactions();
  }, [loadTransactions]);

  const handleResetFilters = () => {
    setRequestNo('');
    setCategoryId('');
    setType('');
    setFrom('');
    setTo('');
    setPage(1);
  };

  return (
    <div className="space-y-6">
      {/* Header bar */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight flex items-center gap-2.5" style={{ color: 'var(--text-primary)' }}>
            <FileText className="w-6 h-6 text-amber-500" />
            Global Inventory Transaction Ledger
          </h1>
          <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
            Complete append-only audit trail ordered newest first by deterministic sequence identity.
          </p>
        </div>
        <div className="flex items-center gap-2.5">
          <Link
            href={baseInventoryUrl}
            className="inline-flex items-center gap-2 px-3 py-1.5 text-xs font-medium rounded-lg transition"
            style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
          >
            Back to Stock
          </Link>
          <button
            onClick={loadTransactions}
            disabled={loading}
            className="inline-flex items-center gap-2 px-3 py-1.5 text-xs font-medium rounded-lg transition"
            style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
          >
            <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin' : ''}`} />
            Refresh
          </button>
        </div>
      </div>

      {/* Unit Totals Summary Cards (CRITICAL: Never sums across different units!) */}
      {data.unitTotals && data.unitTotals.length > 0 && (
        <div className="space-y-2">
          <div className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>
            Volume Totals by Unit of Measure (Filtered)
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            {data.unitTotals.map((u) => (
              <div
                key={u.unitAbbreviation}
                className="p-3.5 rounded-xl shadow-sm"
                style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
              >
                <div className="flex items-center justify-between">
                  <span className="text-xs font-bold font-mono text-amber-500">
                    Unit: {u.unitAbbreviation}
                  </span>
                  <span className="text-[11px]" style={{ color: 'var(--text-muted)' }}>Separated Sum</span>
                </div>
                <div className="mt-2 grid grid-cols-2 gap-2 text-xs">
                  <div>
                    <span className="block text-[10px]" style={{ color: 'var(--text-muted)' }}>Received (IN)</span>
                    <span className="font-mono font-bold text-emerald-500">
                      +{Number(u.totalIn).toLocaleString(undefined, { minimumFractionDigits: 2 })}
                    </span>
                  </div>
                  <div>
                    <span className="block text-[10px]" style={{ color: 'var(--text-muted)' }}>Dispatched (OUT)</span>
                    <span className="font-mono font-bold text-indigo-500">
                      -{Number(u.totalOut).toLocaleString(undefined, { minimumFractionDigits: 2 })}
                    </span>
                  </div>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Filter toolbar */}
      <div className="p-4 rounded-xl shadow-sm grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        {/* Request # search */}
        <div className="relative">
          <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
          <input
            type="text"
            value={requestNo}
            onChange={(e) => {
              setRequestNo(e.target.value);
              setPage(1);
            }}
            placeholder="Search Request #..."
            className="w-full pl-9 pr-3 py-2 text-xs rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          />
        </div>

        {/* Category filter */}
        <div className="relative">
          <Layers className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
          <select
            value={categoryId}
            onChange={(e) => {
              setCategoryId(e.target.value);
              setPage(1);
            }}
            className="w-full pl-9 pr-3 py-2 text-xs rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          >
            <option value="">All Categories</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </div>

        {/* Transaction Type */}
        <div className="relative">
          <Filter className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
          <select
            value={type}
            onChange={(e) => {
              setType(e.target.value);
              setPage(1);
            }}
            className="w-full pl-9 pr-3 py-2 text-xs rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          >
            <option value="">All Types</option>
            <option value="IN">Inbound (IN)</option>
            <option value="OUT">Outbound (OUT)</option>
            <option value="ADJUSTMENT">Adjustment</option>
            <option value="WASTAGE">Wastage / Disposal</option>
          </select>
        </div>

        {/* From Date */}
        <div>
          <input
            type="date"
            value={from}
            onChange={(e) => {
              setFrom(e.target.value);
              setPage(1);
            }}
            className="w-full px-3 py-2 text-xs rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          />
        </div>

        {/* To Date + Reset */}
        <div className="flex items-center gap-2">
          <input
            type="date"
            value={to}
            onChange={(e) => {
              setTo(e.target.value);
              setPage(1);
            }}
            className="w-full px-3 py-2 text-xs rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          />
          <button
            onClick={handleResetFilters}
            title="Reset Filters"
            className="p-2 rounded-lg transition"
            style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
          >
            <RotateCcw className="w-3.5 h-3.5" />
          </button>
        </div>
      </div>

      {/* Table view */}
      <div className="overflow-hidden rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="uppercase tracking-wider border-b" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' }}>
              <tr>
                <th className="px-3.5 py-3 font-semibold">Seq</th>
                <th className="px-3.5 py-3 font-semibold">Date &amp; Time</th>
                <th className="px-3.5 py-3 font-semibold">Material</th>
                <th className="px-3.5 py-3 font-semibold">Category</th>
                <th className="px-3.5 py-3 font-semibold">Type</th>
                <th className="px-3.5 py-3 font-semibold text-right">Quantity</th>
                <th className="px-3.5 py-3 font-semibold text-right">Before / After</th>
                <th className="px-3.5 py-3 font-semibold">Request #</th>
                <th className="px-3.5 py-3 font-semibold">Operator</th>
              </tr>
            </thead>
            <tbody className="divide-y font-mono" style={{ borderColor: 'var(--border-base)' }}>
              {loading ? (
                <tr>
                  <td colSpan={9} className="px-4 py-12 text-center font-sans" style={{ color: 'var(--text-muted)' }}>
                    <RefreshCw className="w-5 h-5 animate-spin mx-auto text-amber-500 mb-1" />
                    Loading global transaction ledger...
                  </td>
                </tr>
              ) : data.items.length === 0 ? (
                <tr>
                  <td colSpan={9} className="px-4 py-12 text-center font-sans" style={{ color: 'var(--text-muted)' }}>
                    No transactions match the filter criteria.
                  </td>
                </tr>
              ) : (
                data.items.map((row) => {
                  const isIn = row.transactionType === 'IN';
                  const isOut = row.transactionType === 'OUT';
                  const isWastage = row.transactionType === 'WASTAGE';

                  return (
                    <tr key={row.id} className="transition" style={{ color: 'var(--text-secondary)' }}>
                      <td className="px-3.5 py-3 font-semibold font-mono" style={{ color: 'var(--text-muted)' }}>
                        #{row.seq}
                      </td>
                      <td className="px-3.5 py-3 whitespace-nowrap font-sans" style={{ color: 'var(--text-secondary)' }}>
                        {new Date(row.createdAt).toLocaleString()}
                      </td>
                      <td className="px-3.5 py-3 font-sans">
                        <Link
                          href={`${baseInventoryUrl}/materials/${row.materialId}`}
                          className="font-medium hover:underline block text-amber-600 dark:text-amber-400"
                        >
                          {row.materialCode}
                        </Link>
                        <span className="text-[11px] block" style={{ color: 'var(--text-primary)' }}>{row.materialName}</span>
                      </td>
                      <td className="px-3.5 py-3 font-sans whitespace-nowrap" style={{ color: 'var(--text-secondary)' }}>
                        {row.categoryName}
                      </td>
                      <td className="px-3.5 py-3 whitespace-nowrap font-sans">
                        <span
                          className="inline-flex items-center px-2 py-0.5 rounded text-[10px] font-semibold"
                          style={{
                            background: isIn ? 'var(--color-success-subtle)' : isOut ? 'var(--color-info-subtle)' : isWastage ? 'var(--color-danger-subtle)' : 'var(--color-warning-subtle)',
                            color: isIn ? 'var(--color-success)' : isOut ? 'var(--color-info)' : isWastage ? 'var(--color-danger)' : 'var(--color-warning)',
                            border: `1px solid ${isIn ? 'var(--color-success-border)' : isOut ? 'var(--color-info-border)' : isWastage ? 'var(--color-danger-border)' : 'var(--color-warning-border)'}`,
                          }}
                        >
                          {row.transactionType}
                        </span>
                      </td>
                      <td
                        className={`px-3.5 py-3 text-right font-bold whitespace-nowrap ${
                          isIn ? 'text-emerald-500' : isOut ? 'text-rose-500' : isWastage ? 'text-rose-700 dark:text-rose-400' : 'text-sky-500'
                        }`}
                      >
                        {isIn ? '+' : (isOut || isWastage) ? '-' : ''}
                        {Number(row.quantity).toFixed(3)}{' '}
                        <span className="text-[10px] font-normal" style={{ color: 'var(--text-muted)' }}>{row.unitAbbreviation}</span>
                      </td>
                      <td className="px-3.5 py-3 text-right whitespace-nowrap" style={{ color: 'var(--text-secondary)' }}>
                        <span>{Number(row.quantityBefore).toFixed(3)}</span>
                        <span style={{ color: 'var(--text-muted)' }}> → </span>
                        <span style={{ color: 'var(--text-primary)' }}>{Number(row.quantityAfter).toFixed(3)}</span>
                      </td>
                      <td className="px-3.5 py-3 font-sans whitespace-nowrap">
                        {row.requestNo ? (
                          <span className="font-mono text-xs text-amber-600 dark:text-amber-400">{row.requestNo}</span>
                        ) : (
                          <span style={{ color: 'var(--text-muted)' }}>—</span>
                        )}
                      </td>
                      <td className="px-3.5 py-3 font-sans whitespace-nowrap" style={{ color: 'var(--text-primary)' }}>
                        {row.performedByName || 'System'}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>

        {/* Pagination footer */}
        <div className="px-4 py-3 border-t flex flex-col sm:flex-row items-center justify-between gap-3 text-xs" style={{ background: 'var(--bg-elevated)', borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
          <div>
            Showing{' '}
            <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>
              {data.totalCount === 0 ? 0 : (page - 1) * pageSize + 1}
            </span>{' '}
            to{' '}
            <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>
              {Math.min(page * pageSize, data.totalCount)}
            </span>{' '}
            of <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{data.totalCount}</span> entries
          </div>
          <div className="flex items-center gap-2">
            <button
              onClick={() => setPage((p) => Math.max(1, p - 1))}
              disabled={page <= 1 || loading}
              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded disabled:opacity-40 disabled:cursor-not-allowed transition"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              <ChevronLeft className="w-3.5 h-3.5" />
              Prev
            </button>
            <span className="px-2 font-mono" style={{ color: 'var(--text-secondary)' }}>
              Page {page} of {data.totalPages || 1}
            </span>
            <button
              onClick={() => setPage((p) => Math.min(data.totalPages || 1, p + 1))}
              disabled={page >= (data.totalPages || 1) || loading}
              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded disabled:opacity-40 disabled:cursor-not-allowed transition"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              Next
              <ChevronRight className="w-3.5 h-3.5" />
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
