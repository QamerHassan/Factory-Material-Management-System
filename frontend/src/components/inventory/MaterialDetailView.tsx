'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { useAuth } from '@/contexts/AuthContext';
import { MaterialStockDetail, MaterialLedgerStatement, MaterialBatch } from '@/types/inventory';
import { inventoryApi } from '@/lib/inventoryApi';
import StockStatusBadge, { BatchExpiryBadge } from './StockStatusBadge';
import {
  ArrowLeft,
  Filter,
  SlidersHorizontal,
  RefreshCw,
  ShieldAlert,
  Boxes,
  Calendar,
  MapPin,
  Unlock,
  Trash2,
} from 'lucide-react';

interface Props {
  materialId: string;
  backUrl: string;
}

export default function MaterialDetailView({ materialId, backUrl }: Props) {
  const { hasRole } = useAuth();
  const isManager = hasRole(['MANAGER', 'ADMIN']);

  const [detail, setDetail] = useState<MaterialStockDetail | null>(null);
  const [ledger, setLedger] = useState<MaterialLedgerStatement | null>(null);
  const [loading, setLoading] = useState(true);
  const [ledgerLoading, setLedgerLoading] = useState(false);

  // Batch action state
  const [disposeModalBatch, setDisposeModalBatch] = useState<MaterialBatch | null>(null);
  const [disposeQty, setDisposeQty] = useState('');
  const [disposeReason, setDisposeReason] = useState('');
  const [actionLoading, setActionLoading] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  // Ledger filters
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [type, setType] = useState('');

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [d, l] = await Promise.all([
        inventoryApi.getMaterialDetail(materialId),
        inventoryApi.getMaterialLedger(materialId),
      ]);
      setDetail(d);
      setLedger(l);
    } catch (err) {
      console.error('Failed to load material detail/ledger:', err);
    } finally {
      setLoading(false);
    }
  }, [materialId]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  const applyLedgerFilter = async () => {
    setLedgerLoading(true);
    try {
      const l = await inventoryApi.getMaterialLedger(materialId, {
        from: from || undefined,
        to: to || undefined,
        type: type || undefined,
      });
      setLedger(l);
    } catch (err) {
      console.error('Failed to filter ledger:', err);
    } finally {
      setLedgerLoading(false);
    }
  };

  const handleReleaseBatch = async (batchId: string) => {
    if (!confirm('Are you sure you want to release this batch from QUARANTINE to AVAILABLE?')) return;
    setActionLoading(true);
    try {
      await inventoryApi.releaseBatch(batchId);
      await loadData();
    } catch (err: any) {
      alert(err?.response?.data?.message || 'Failed to release batch');
    } finally {
      setActionLoading(false);
    }
  };

  const handleDisposeBatch = async () => {
    if (!disposeModalBatch) return;
    const qty = parseFloat(disposeQty);
    if (isNaN(qty) || qty <= 0 || qty > disposeModalBatch.quantityOnHand) {
      setActionError(`Quantity must be between 0.001 and ${disposeModalBatch.quantityOnHand}`);
      return;
    }
    if (!disposeReason.trim()) {
      setActionError('Disposal reason is required');
      return;
    }
    setActionLoading(true);
    setActionError(null);
    try {
      await inventoryApi.disposeBatch(disposeModalBatch.id, qty, disposeReason.trim());
      setDisposeModalBatch(null);
      setDisposeQty('');
      setDisposeReason('');
      await loadData();
    } catch (err: any) {
      setActionError(err?.response?.data?.message || 'Failed to dispose batch');
    } finally {
      setActionLoading(false);
    }
  };

  if (loading) {
    return (
      <div className="flex flex-col items-center justify-center py-24 gap-3">
        <RefreshCw className="w-8 h-8 animate-spin text-amber-500" />
        <span className="text-sm" style={{ color: 'var(--text-secondary)' }}>Loading material ledger statement...</span>
      </div>
    );
  }

  if (!detail) {
    return (
      <div className="p-8 text-center rounded-xl space-y-4 shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <p style={{ color: 'var(--text-secondary)' }}>Material not found.</p>
        <Link
          href={backUrl}
          className="inline-flex items-center gap-2 px-4 py-2 rounded-lg text-sm transition"
          style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
        >
          <ArrowLeft className="w-4 h-4" />
          Back to Inventory
        </Link>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* Back button & Title */}
      <div className="flex items-center justify-between">
        <Link
          href={backUrl}
          className="inline-flex items-center gap-2 text-xs font-medium transition hover:underline"
          style={{ color: 'var(--color-primary)' }}
        >
          <ArrowLeft className="w-4 h-4" />
          Back to Inventory
        </Link>
        <button
          onClick={loadData}
          className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs rounded-lg transition"
          style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
        >
          <RefreshCw className="w-3.5 h-3.5" />
          Refresh
        </button>
      </div>

      {/* Material Header Card */}
      <div className="p-6 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex flex-col md:flex-row md:items-start justify-between gap-6">
          <div className="space-y-2">
            <div className="flex items-center gap-3">
              <span className="px-2.5 py-0.5 rounded font-mono text-xs font-semibold text-amber-600 dark:text-amber-400" style={{ background: 'rgba(245, 158, 11, 0.1)', border: '1px solid rgba(245, 158, 11, 0.25)' }}>
                {detail.materialCode}
              </span>
              <StockStatusBadge status={detail.status} />
              {!detail.isActive && (
                <span className="text-xs px-2 py-0.5 rounded" style={{ background: 'var(--bg-elevated)', color: 'var(--text-muted)' }}>
                  Inactive
                </span>
              )}
            </div>
            <h1 className="text-2xl font-bold" style={{ color: 'var(--text-primary)' }}>{detail.materialName}</h1>
            {detail.description && (
              <p className="text-sm max-w-2xl" style={{ color: 'var(--text-secondary)' }}>{detail.description}</p>
            )}
            <div className="flex flex-wrap items-center gap-4 text-xs pt-2" style={{ color: 'var(--text-secondary)' }}>
              <div>
                Category: <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{detail.categoryName}</span>
              </div>
              <div>•</div>
              <div>
                Unit: <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{detail.unitName} ({detail.unitAbbreviation})</span>
              </div>
              <div>•</div>
              <div>
                Min / Max: <span className="font-medium font-mono" style={{ color: 'var(--text-primary)' }}>{Number(detail.minimumStock).toFixed(0)} / {detail.maximumStock !== null ? Number(detail.maximumStock).toFixed(0) : '—'}</span>
              </div>
            </div>
          </div>

          {/* Current Balance Box */}
          <div className="p-4 rounded-xl min-w-[220px] text-right shadow-sm" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Current Stock On Hand</div>
            <div className="text-3xl font-extrabold font-mono mt-1" style={{ color: 'var(--text-primary)' }}>
              {Number(detail.quantityOnHand).toLocaleString(undefined, { minimumFractionDigits: 3, maximumFractionDigits: 3 })}
            </div>
            <div className="text-xs font-medium mt-0.5 text-amber-600 dark:text-amber-400">
              {detail.unitAbbreviation}
            </div>
          </div>
        </div>
      </div>

      {/* Batches & Locations Section */}
      <div className="space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div>
            <h2 className="text-lg font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Boxes className="w-5 h-5 text-amber-500" />
              Physical Batches & Storage Locations
            </h2>
            <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>
              Batches received, expiry tracking, physical warehouse storage locations, and quarantine release/disposal controls.
            </p>
          </div>
        </div>

        {/* Batches Table Card */}
        <div className="rounded-xl shadow-sm overflow-hidden" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="overflow-x-auto">
            <table className="w-full text-xs text-left">
              <thead className="uppercase tracking-wider font-semibold border-b" style={{ background: 'var(--bg-elevated)', borderColor: 'var(--border-base)', color: 'var(--text-muted)' }}>
                <tr>
                  <th className="py-3 px-4">Batch Number</th>
                  <th className="py-3 px-4">Status</th>
                  <th className="py-3 px-4">Storage Location</th>
                  <th className="py-3 px-4">Expiry Date</th>
                  <th className="py-3 px-4 text-right">Stock On Hand</th>
                  {isManager && <th className="py-3 px-4 text-center">QC / Disposal Action</th>}
                </tr>
              </thead>
              <tbody className="divide-y" style={{ borderColor: 'var(--border-base)' }}>
                {detail.batches && detail.batches.length > 0 ? (
                  detail.batches.map((b) => {
                    const isExpired = b.expiryDate && new Date(b.expiryDate).getTime() <= Date.now();
                    const isExpiringSoon = b.expiryDate && !isExpired && (new Date(b.expiryDate).getTime() - Date.now()) < 7 * 24 * 60 * 60 * 1000;

                    return (
                      <tr key={b.id} className="hover:bg-amber-500/5 transition">
                        <td className="py-3 px-4">
                          <div className="font-mono font-bold text-amber-600 dark:text-amber-400">{b.batchNo}</div>
                          {b.supplierBatchRef && (
                            <div className="text-[11px]" style={{ color: 'var(--text-muted)' }}>Supplier Ref: {b.supplierBatchRef}</div>
                          )}
                        </td>
                        <td className="py-3 px-4">
                          <span className={`inline-flex items-center px-2 py-0.5 rounded text-[11px] font-semibold ${
                            b.status === 'AVAILABLE' ? 'bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border border-emerald-500/20' :
                            b.status === 'QUARANTINE' ? 'bg-amber-500/10 text-amber-600 dark:text-amber-400 border border-amber-500/20' :
                            b.status === 'EXPIRED' ? 'bg-rose-500/10 text-rose-600 dark:text-rose-400 border border-rose-500/20' :
                            b.status === 'DEPLETED' ? 'bg-gray-500/10 text-gray-500 border border-gray-500/20' :
                            b.status === 'DISPOSED' ? 'bg-rose-900/10 text-rose-700 dark:text-rose-300 border border-rose-900/20' :
                            'bg-blue-500/10 text-blue-600 dark:text-blue-400 border border-blue-500/20'
                          }`}>
                            {b.status}
                          </span>
                        </td>
                        <td className="py-3 px-4">
                          {b.storageLocationCode ? (
                            <span className="inline-flex items-center gap-1 font-medium" style={{ color: 'var(--text-primary)' }}>
                              <MapPin className="w-3.5 h-3.5 text-amber-500" />
                              <span className="font-mono">{b.storageLocationCode}</span>
                              {b.storageLocationName && <span style={{ color: 'var(--text-secondary)' }}>({b.storageLocationName})</span>}
                            </span>
                          ) : (
                            <span style={{ color: 'var(--text-muted)' }}>Unassigned Location</span>
                          )}
                        </td>
                        <td className="py-3 px-4">
                          <div className="flex flex-col gap-1 items-start">
                            <BatchExpiryBadge expiryDate={b.expiryDate} status={b.status} />
                            {b.expiryDate && (
                              <span className="text-[11px] font-mono" style={{ color: 'var(--text-muted)' }}>
                                {new Date(b.expiryDate).toLocaleDateString()}
                              </span>
                            )}
                          </div>
                        </td>
                        <td className="py-3 px-4 text-right font-mono font-bold" style={{ color: 'var(--text-primary)' }}>
                          {Number(b.quantityOnHand).toFixed(3)} {b.unitAbbreviation}
                        </td>
                        {isManager && (
                          <td className="py-3 px-4 text-center">
                            <div className="flex items-center justify-center gap-2">
                              {b.status === 'QUARANTINE' && (
                                <button
                                  onClick={() => handleReleaseBatch(b.id)}
                                  disabled={actionLoading}
                                  className="inline-flex items-center gap-1 px-2.5 py-1 text-[11px] rounded font-semibold bg-emerald-600 hover:bg-emerald-700 text-white transition disabled:opacity-50"
                                >
                                  <Unlock className="w-3 h-3" />
                                  Release
                                </button>
                              )}
                              {b.quantityOnHand > 0 && (
                                <button
                                  onClick={() => {
                                    setDisposeModalBatch(b);
                                    setDisposeQty(b.quantityOnHand.toString());
                                    setDisposeReason(b.status === 'EXPIRED' ? 'Expired stock disposal' : b.status === 'QUARANTINE' ? 'Failed QC rejection disposal' : 'Stock wastage disposal');
                                    setActionError(null);
                                  }}
                                  disabled={actionLoading}
                                  className="inline-flex items-center gap-1 px-2.5 py-1 text-[11px] rounded font-semibold bg-rose-600 hover:bg-rose-700 text-white transition disabled:opacity-50"
                                >
                                  <Trash2 className="w-3 h-3" />
                                  Dispose
                                </button>
                              )}
                            </div>
                          </td>
                        )}
                      </tr>
                    );
                  })
                ) : (
                  <tr>
                    <td colSpan={isManager ? 6 : 5} className="py-8 text-center" style={{ color: 'var(--text-muted)' }}>
                      No batches recorded for this material.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      {/* Ledger Statement Section */}
      <div className="space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div>
            <h2 className="text-lg font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <SlidersHorizontal className="w-5 h-5 text-amber-500" />
              Stock Movement Ledger
            </h2>
            <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>
              Deterministic, strictly ordered transaction statement with running balance verification.
            </p>
          </div>
        </div>

        {/* Ledger Filter Toolbar */}
        <div className="p-4 rounded-xl shadow-sm grid grid-cols-1 sm:grid-cols-4 gap-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div>
            <label className="block text-[11px] font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>From Date</label>
            <input
              type="date"
              value={from}
              onChange={(e) => setFrom(e.target.value)}
              className="w-full px-3 py-1.5 text-xs rounded-lg focus:outline-none transition"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>
          <div>
            <label className="block text-[11px] font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>To Date</label>
            <input
              type="date"
              value={to}
              onChange={(e) => setTo(e.target.value)}
              className="w-full px-3 py-1.5 text-xs rounded-lg focus:outline-none transition"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>
          <div>
            <label className="block text-[11px] font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>Transaction Type</label>
            <select
              value={type}
              onChange={(e) => setType(e.target.value)}
              className="w-full px-3 py-1.5 text-xs rounded-lg focus:outline-none transition"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            >
              <option value="">All Types</option>
              <option value="IN">Inbound (IN)</option>
              <option value="OUT">Outbound (OUT)</option>
              <option value="WASTAGE">Wastage / Disposal</option>
              <option value="ADJUSTMENT">Adjustment</option>
            </select>
          </div>
          <div className="flex items-end">
            <button
              onClick={applyLedgerFilter}
              disabled={ledgerLoading}
              className="w-full inline-flex items-center justify-center gap-1.5 px-3 py-1.5 text-xs rounded-lg transition font-semibold"
              style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
            >
              <Filter className="w-3.5 h-3.5" />
              {ledgerLoading ? 'Filtering...' : 'Apply Filter'}
            </button>
          </div>
        </div>

        {/* Ledger Summary Stats */}
        {ledger && (
          <div className="grid grid-cols-2 sm:grid-cols-5 gap-2.5 text-xs">
            <div className="p-3 rounded-lg shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <span style={{ color: 'var(--text-muted)' }}>Opening Balance</span>
              <div className="text-base font-bold font-mono mt-0.5" style={{ color: 'var(--text-primary)' }}>
                {Number(ledger.openingBalance).toFixed(3)}
              </div>
            </div>
            <div className="p-3 rounded-lg shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <span className="text-emerald-500 font-medium">Total Received (IN)</span>
              <div className="text-base font-bold font-mono text-emerald-500 mt-0.5">
                +{Number(ledger.totalIn).toFixed(3)}
              </div>
            </div>
            <div className="p-3 rounded-lg shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <span className="text-indigo-500 font-medium">Total Dispatched (OUT)</span>
              <div className="text-base font-bold font-mono text-indigo-500 mt-0.5">
                -{Number(ledger.totalOut).toFixed(3)}
              </div>
            </div>
            <div className="p-3 rounded-lg shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <span className="text-sky-500 font-medium">Net Adjustments</span>
              <div className="text-base font-bold font-mono text-sky-500 mt-0.5">
                {Number(ledger.totalAdjustment) >= 0 ? '+' : ''}{Number(ledger.totalAdjustment).toFixed(3)}
              </div>
            </div>
            <div className="p-3 rounded-lg shadow-sm col-span-2 sm:col-span-1" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <span className="font-semibold text-amber-500">Closing Balance</span>
              <div className="text-base font-bold font-mono text-amber-500 mt-0.5">
                {Number(ledger.closingBalance).toFixed(3)}
              </div>
            </div>
          </div>
        )}

        {/* Ledger Table */}
        <div className="overflow-hidden rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead className="uppercase tracking-wider border-b" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' }}>
                <tr>
                  <th className="px-3.5 py-3 font-semibold">Seq</th>
                  <th className="px-3.5 py-3 font-semibold">Date &amp; Time</th>
                  <th className="px-3.5 py-3 font-semibold">Type</th>
                  <th className="px-3.5 py-3 font-semibold text-right">Movement</th>
                  <th className="px-3.5 py-3 font-semibold text-right">Before</th>
                  <th className="px-3.5 py-3 font-semibold text-right">After</th>
                  <th className="px-3.5 py-3 font-semibold text-right">Running Balance</th>
                  <th className="px-3.5 py-3 font-semibold">Request #</th>
                  <th className="px-3.5 py-3 font-semibold">Operator</th>
                  <th className="px-3.5 py-3 font-semibold text-center">Continuity</th>
                </tr>
              </thead>
              <tbody className="divide-y font-mono" style={{ borderColor: 'var(--border-base)' }}>
                {ledgerLoading ? (
                  <tr>
                    <td colSpan={10} className="px-4 py-12 text-center font-sans" style={{ color: 'var(--text-muted)' }}>
                      <RefreshCw className="w-5 h-5 animate-spin mx-auto text-amber-500 mb-1" />
                      Loading ledger entries...
                    </td>
                  </tr>
                ) : !ledger || ledger.rows.length === 0 ? (
                  <tr>
                    <td colSpan={10} className="px-4 py-12 text-center font-sans" style={{ color: 'var(--text-muted)' }}>
                      No ledger transactions found for this material under the current filter.
                    </td>
                  </tr>
                ) : (
                  ledger.rows.map((row) => {
                    const isIn = row.transactionType === 'IN';
                    const isOut = row.transactionType === 'OUT';
                    const isWastage = row.transactionType === 'WASTAGE';

                    return (
                      <tr
                        key={row.id}
                        className="transition"
                        style={{
                          background: row.chainBreak ? 'var(--color-danger-subtle)' : undefined,
                          borderLeft: row.chainBreak ? '3px solid var(--color-danger)' : undefined,
                          color: 'var(--text-secondary)',
                        }}
                      >
                        <td className="px-3.5 py-3 font-semibold" style={{ color: 'var(--text-muted)' }}>#{row.seq}</td>
                        <td className="px-3.5 py-3 whitespace-nowrap font-sans" style={{ color: 'var(--text-secondary)' }}>
                          {new Date(row.createdAt).toLocaleString()}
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
                          {Number(row.quantity).toFixed(3)}
                        </td>
                        <td className="px-3.5 py-3 text-right whitespace-nowrap" style={{ color: 'var(--text-secondary)' }}>
                          {Number(row.quantityBefore).toFixed(3)}
                        </td>
                        <td className="px-3.5 py-3 text-right whitespace-nowrap" style={{ color: 'var(--text-primary)' }}>
                          {Number(row.quantityAfter).toFixed(3)}
                        </td>
                        <td className="px-3.5 py-3 text-right font-bold whitespace-nowrap" style={{ color: 'var(--text-primary)' }}>
                          {Number(row.runningBalance).toFixed(3)}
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
                        <td className="px-3.5 py-3 text-center whitespace-nowrap font-sans">
                          {row.chainBreak ? (
                            <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded text-[10px] font-semibold" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}>
                              <ShieldAlert className="w-3 h-3" />
                              Break
                            </span>
                          ) : (
                            <span className="text-emerald-500 text-xs font-medium">✓ Continuous</span>
                          )}
                        </td>
                      </tr>
                    );
                  })
                )}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      {/* Dispose Modal */}
      {disposeModalBatch && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm">
          <div className="w-full max-w-md p-6 rounded-2xl shadow-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="flex items-center gap-3">
              <div className="p-2.5 rounded-xl bg-rose-500/10 text-rose-500">
                <Trash2 className="w-6 h-6" />
              </div>
              <div>
                <h3 className="text-lg font-bold" style={{ color: 'var(--text-primary)' }}>Dispose Batch Stock (Wastage)</h3>
                <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>Batch: {disposeModalBatch.batchNo}</p>
              </div>
            </div>

            {actionError && (
              <div className="p-3 rounded-lg text-xs bg-rose-500/10 text-rose-600 dark:text-rose-400 border border-rose-500/20">
                {actionError}
              </div>
            )}

            <div className="space-y-3 text-xs">
              <div>
                <label className="block font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>
                  Disposal Quantity (Max: {disposeModalBatch.quantityOnHand} {disposeModalBatch.unitAbbreviation})
                </label>
                <input
                  type="number"
                  step="0.001"
                  min="0.001"
                  max={disposeModalBatch.quantityOnHand}
                  value={disposeQty}
                  onChange={(e) => setDisposeQty(e.target.value)}
                  className="w-full px-3 py-2 text-sm rounded-lg font-mono focus:outline-none transition"
                  style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
                />
              </div>

              <div>
                <label className="block font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>
                  Disposal Reason / Justification
                </label>
                <textarea
                  rows={3}
                  value={disposeReason}
                  onChange={(e) => setDisposeReason(e.target.value)}
                  placeholder="e.g. Expired product, physical packaging damage, contaminated stock"
                  className="w-full px-3 py-2 text-xs rounded-lg focus:outline-none transition"
                  style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
                />
              </div>
            </div>

            <div className="flex items-center justify-end gap-3 pt-2">
              <button
                type="button"
                onClick={() => setDisposeModalBatch(null)}
                disabled={actionLoading}
                className="px-4 py-2 text-xs font-semibold rounded-lg transition"
                style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', border: '1px solid var(--border-base)' }}
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={handleDisposeBatch}
                disabled={actionLoading}
                className="px-4 py-2 text-xs font-semibold rounded-lg bg-rose-600 hover:bg-rose-700 text-white transition disabled:opacity-50"
              >
                {actionLoading ? 'Processing...' : 'Confirm Disposal'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
