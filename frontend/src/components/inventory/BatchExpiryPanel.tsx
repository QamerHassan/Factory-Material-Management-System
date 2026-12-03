'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { useAuth } from '@/contexts/AuthContext';
import { inventoryApi } from '@/lib/inventoryApi';
import { MaterialBatch } from '@/types/inventory';
import {
  AlertTriangle,
  Calendar,
  MapPin,
  RefreshCw,
  Unlock,
  Trash2,
  PackageX,
  ArrowRight,
  ShieldAlert,
} from 'lucide-react';

interface Props {
  expiringDays?: number;
  materialDetailPrefix?: string;
  showActions?: boolean;
}

export default function BatchExpiryPanel({
  expiringDays = 14,
  materialDetailPrefix = '/manager/inventory/materials',
  showActions = true,
}: Props) {
  const { hasRole } = useAuth();
  const isManager = hasRole(['MANAGER', 'ADMIN']);

  const [expired, setExpired] = useState<MaterialBatch[]>([]);
  const [expiring, setExpiring] = useState<MaterialBatch[]>([]);
  const [loading, setLoading] = useState(true);
  const [actionLoading, setActionLoading] = useState<string | null>(null);

  const loadBatches = useCallback(async () => {
    setLoading(true);
    try {
      const [expiredRes, expiringRes] = await Promise.all([
        inventoryApi.getExpiredBatches(),
        inventoryApi.getExpiringBatches(expiringDays),
      ]);
      setExpired(expiredRes || []);
      setExpiring((expiringRes || []).filter((b) => b.status !== 'EXPIRED'));
    } catch (err) {
      console.error('Failed to load batch expiry data:', err);
    } finally {
      setLoading(false);
    }
  }, [expiringDays]);

  useEffect(() => {
    loadBatches();
  }, [loadBatches]);

  const handleRelease = async (batchId: string) => {
    if (!confirm('Release this QUARANTINE batch to AVAILABLE?')) return;
    setActionLoading(batchId);
    try {
      await inventoryApi.releaseBatch(batchId);
      await loadBatches();
    } catch (err: any) {
      alert(err?.response?.data?.message || 'Release failed.');
    } finally {
      setActionLoading(null);
    }
  };

  const handleDispose = async (batch: MaterialBatch) => {
    const reason = prompt(
      `Disposal reason for Batch ${batch.batchNo} (qty: ${batch.quantityOnHand} ${batch.unitAbbreviation}):`
    );
    if (!reason?.trim()) return;
    setActionLoading(batch.id);
    try {
      await inventoryApi.disposeBatch(batch.id, batch.quantityOnHand, reason.trim());
      await loadBatches();
    } catch (err: any) {
      alert(err?.response?.data?.message || 'Disposal failed.');
    } finally {
      setActionLoading(null);
    }
  };

  const totalAlerts = expired.length + expiring.length;

  if (!loading && totalAlerts === 0) return null;

  const renderBatchRow = (batch: MaterialBatch, isExpiredBatch: boolean) => {
    const daysLeft = batch.expiryDate
      ? Math.ceil((new Date(batch.expiryDate).getTime() - Date.now()) / (1000 * 60 * 60 * 24))
      : null;
    const isBusy = actionLoading === batch.id;

    return (
      <div
        key={batch.id}
        className="flex flex-col sm:flex-row sm:items-center gap-3 p-3.5 rounded-xl transition"
        style={{
          background: isExpiredBatch ? 'rgba(244,63,94,0.04)' : 'rgba(245,158,11,0.04)',
          border: `1px solid ${isExpiredBatch ? 'rgba(244,63,94,0.15)' : 'rgba(245,158,11,0.15)'}`,
        }}
      >
        <div className="flex-1 min-w-0 space-y-0.5">
          <div className="flex items-center gap-2 flex-wrap">
            <span
              className="font-mono font-bold text-xs"
              style={{ color: isExpiredBatch ? 'var(--color-danger)' : 'var(--color-warning)' }}
            >
              {batch.batchNo}
            </span>
            <span
              className="text-[10px] px-1.5 py-0.5 rounded font-semibold"
              style={{
                background: isExpiredBatch ? 'var(--color-danger-subtle)' : 'var(--color-warning-subtle)',
                color: isExpiredBatch ? 'var(--color-danger)' : 'var(--color-warning)',
                border: `1px solid ${isExpiredBatch ? 'var(--color-danger-border)' : 'var(--color-warning-border)'}`,
              }}
            >
              {isExpiredBatch ? 'EXPIRED' : `${daysLeft}d left`}
            </span>
            <span
              className="text-[10px] px-1.5 py-0.5 rounded font-medium"
              style={{ background: 'var(--bg-elevated)', color: 'var(--text-muted)', border: '1px solid var(--border-base)' }}
            >
              {batch.status}
            </span>
          </div>
          <div className="text-xs font-medium" style={{ color: 'var(--text-primary)' }}>
            {batch.materialName}{' '}
            <span style={{ color: 'var(--text-muted)' }}>({batch.materialCode})</span>
          </div>
          <div className="flex items-center gap-3 text-[11px]" style={{ color: 'var(--text-muted)' }}>
            {batch.storageLocationCode && (
              <span className="flex items-center gap-1">
                <MapPin className="w-3 h-3" />
                {batch.storageLocationCode}
              </span>
            )}
            {batch.expiryDate && (
              <span className="flex items-center gap-1">
                <Calendar className="w-3 h-3" />
                {new Date(batch.expiryDate).toLocaleDateString()}
              </span>
            )}
            <span className="font-mono font-semibold" style={{ color: 'var(--text-secondary)' }}>
              {Number(batch.quantityOnHand).toFixed(3)} {batch.unitAbbreviation}
            </span>
          </div>
        </div>

        <div className="flex items-center gap-2 shrink-0">
          {showActions && isManager && (
            <>
              {batch.status === 'QUARANTINE' && (
                <button
                  onClick={() => handleRelease(batch.id)}
                  disabled={isBusy}
                  className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-[11px] font-semibold bg-emerald-600 hover:bg-emerald-700 text-white transition disabled:opacity-50"
                >
                  {isBusy ? <RefreshCw className="w-3 h-3 animate-spin" /> : <Unlock className="w-3 h-3" />}
                  Release
                </button>
              )}
              {batch.quantityOnHand > 0 && (
                <button
                  onClick={() => handleDispose(batch)}
                  disabled={isBusy}
                  className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-[11px] font-semibold bg-rose-600 hover:bg-rose-700 text-white transition disabled:opacity-50"
                >
                  {isBusy ? <RefreshCw className="w-3 h-3 animate-spin" /> : <Trash2 className="w-3 h-3" />}
                  Dispose
                </button>
              )}
            </>
          )}
          {batch.materialId && (
            <Link
              href={`${materialDetailPrefix}/${batch.materialId}`}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-[11px] font-medium transition"
              style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}
            >
              View <ArrowRight className="w-3 h-3" />
            </Link>
          )}
        </div>
      </div>
    );
  };

  return (
    <div className="rounded-2xl overflow-hidden shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
      <div
        className="px-5 py-4 flex items-center justify-between"
        style={{ borderBottom: '1px solid var(--border-base)', background: 'var(--bg-elevated)' }}
      >
        <div className="flex items-center gap-3">
          <div className="p-2 rounded-xl" style={{ background: 'rgba(244,63,94,0.1)', border: '1px solid rgba(244,63,94,0.2)' }}>
            <ShieldAlert className="w-5 h-5 text-rose-500" />
          </div>
          <div>
            <h2 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              Batch Expiry Alerts
              {!loading && totalAlerts > 0 && (
                <span className="text-[10px] px-2 py-0.5 rounded-full font-bold animate-pulse"
                  style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}>
                  {totalAlerts} Alert{totalAlerts !== 1 ? 's' : ''}
                </span>
              )}
            </h2>
            <p className="text-xs mt-0.5" style={{ color: 'var(--text-secondary)' }}>
              Expired stock and batches expiring within {expiringDays} days requiring action.
            </p>
          </div>
        </div>
        <button
          onClick={loadBatches}
          disabled={loading}
          className="p-2 rounded-lg transition"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}
          title="Refresh"
        >
          <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin' : ''}`} />
        </button>
      </div>

      <div className="p-4 space-y-4">
        {loading ? (
          <div className="py-8 text-center text-sm flex items-center justify-center gap-2" style={{ color: 'var(--text-muted)' }}>
            <RefreshCw className="w-4 h-4 animate-spin text-amber-500" />
            Checking batch expiry status...
          </div>
        ) : (
          <>
            {expired.length > 0 && (
              <div className="space-y-2">
                <div className="flex items-center gap-2 text-xs font-bold uppercase tracking-wider" style={{ color: 'var(--color-danger)' }}>
                  <PackageX className="w-3.5 h-3.5" />
                  Expired Batches ({expired.length})
                </div>
                <div className="space-y-2">{expired.map((b) => renderBatchRow(b, true))}</div>
              </div>
            )}
            {expiring.length > 0 && (
              <div className="space-y-2">
                <div className="flex items-center gap-2 text-xs font-bold uppercase tracking-wider" style={{ color: 'var(--color-warning)' }}>
                  <AlertTriangle className="w-3.5 h-3.5" />
                  Expiring Within {expiringDays} Days ({expiring.length})
                </div>
                <div className="space-y-2">{expiring.map((b) => renderBatchRow(b, false))}</div>
              </div>
            )}
          </>
        )}
      </div>
    </div>
  );
}
