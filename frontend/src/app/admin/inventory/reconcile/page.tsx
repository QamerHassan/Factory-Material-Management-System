'use client';

import React, { useState, useEffect } from 'react';
import Link from 'next/link';
import AppShell from '@/components/layout/AppShell';
import { ReconcileResult, ReconcileRun } from '@/types/inventory';
import { inventoryApi } from '@/lib/inventoryApi';
import {
  ShieldCheck,
  ShieldAlert,
  ArrowLeft,
  RefreshCw,
  AlertTriangle,
  History,
  CheckCircle2,
  XCircle,
  HelpCircle,
} from 'lucide-react';

export default function AdminReconcilePage() {
  const [result, setResult] = useState<ReconcileResult | null>(null);
  const [runs, setRuns] = useState<ReconcileRun[]>([]);
  const [runsLoading, setRunsLoading] = useState(true);
  const [showConfirmModal, setShowConfirmModal] = useState(false);
  const [reconciling, setReconciling] = useState(false);

  const loadRuns = async () => {
    setRunsLoading(true);
    try {
      const r = await inventoryApi.getReconcileRuns();
      setRuns(r);
    } catch (err) {
      console.error('Failed to load reconcile runs history:', err);
    } finally {
      setRunsLoading(false);
    }
  };

  useEffect(() => {
    loadRuns();
  }, []);

  const handleRunReconcile = async () => {
    setShowConfirmModal(false);
    setReconciling(true);
    try {
      const res = await inventoryApi.reconcile();
      setResult(res);
      await loadRuns();
    } catch (err) {
      console.error('Reconciliation execution failed:', err);
    } finally {
      setReconciling(false);
    }
  };

  return (
    <AppShell requiredRole="Admin">
      <div className="space-y-6">
        {/* Header bar */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div>
            <div className="flex items-center gap-2 mb-1">
              <Link
                href="/admin/inventory"
                className="text-xs inline-flex items-center gap-1 transition hover:underline"
                style={{ color: 'var(--color-primary)' }}
              >
                <ArrowLeft className="w-3.5 h-3.5" />
                Back to Inventory
              </Link>
            </div>
            <h1 className="text-2xl font-bold tracking-tight flex items-center gap-2.5" style={{ color: 'var(--text-primary)' }}>
              <ShieldCheck className="w-6 h-6 text-amber-500" />
              Cryptographic Inventory Reconciliation
            </h1>
            <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
              Strictly read-only automated balance verification &amp; transaction continuity validator.
            </p>
          </div>
          <div>
            <button
              onClick={() => setShowConfirmModal(true)}
              disabled={reconciling}
              className="inline-flex items-center gap-2 px-4 py-2 rounded-lg font-semibold text-xs tracking-wide shadow-sm transition disabled:opacity-50"
              style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
            >
              <RefreshCw className={`w-4 h-4 ${reconciling ? 'animate-spin' : ''}`} />
              {reconciling ? 'Reconciling Ledger...' : 'Run Reconciliation Check'}
            </button>
          </div>
        </div>

        {/* Explain Card */}
        <div className="p-4 rounded-xl text-xs flex items-start gap-3 shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
          <HelpCircle className="w-4 h-4 text-amber-500 shrink-0 mt-0.5" />
          <div className="space-y-1">
            <p className="font-semibold" style={{ color: 'var(--text-primary)' }}>How Reconciliation Works</p>
            <p>
              Reconciliation performs a non-destructive mathematical audit: it sums every transaction in the append-only ledger for all materials, compares it with the current physical stock in <code className="text-amber-500">inventory_stock</code>, and inspects the monotonic integrity of sequence numbers (<code className="text-amber-500">seq</code>) to detect any missing, altered, or out-of-order records.
            </p>
          </div>
        </div>

        {/* Latest Run Status Banner */}
        {result && (
          <div
            className="p-6 rounded-xl border shadow-sm transition"
            style={{
              background: result.status === 'CLEAN' ? 'var(--color-success-subtle)' : 'var(--color-danger-subtle)',
              borderColor: result.status === 'CLEAN' ? 'var(--color-success-border)' : 'var(--color-danger-border)',
              color: result.status === 'CLEAN' ? 'var(--color-success)' : 'var(--color-danger)',
            }}
          >
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
              <div className="flex items-center gap-3.5">
                {result.status === 'CLEAN' ? (
                  <div className="p-3 rounded-full" style={{ background: 'rgba(16, 185, 129, 0.15)', border: '1px solid var(--color-success-border)', color: 'var(--color-success)' }}>
                    <CheckCircle2 className="w-8 h-8" />
                  </div>
                ) : (
                  <div className="p-3 rounded-full" style={{ background: 'rgba(239, 68, 68, 0.15)', border: '1px solid var(--color-danger-border)', color: 'var(--color-danger)' }}>
                    <ShieldAlert className="w-8 h-8" />
                  </div>
                )}
                <div>
                  <div className="text-xs uppercase tracking-wider font-semibold opacity-80">
                    Audit Verification Status
                  </div>
                  <div className="text-2xl font-bold font-mono tracking-tight mt-0.5">
                    {result.status === 'CLEAN'
                      ? 'CLEAN — 100% INVENTORY CONSISTENCY'
                      : `MISMATCHES DETECTED (${result.mismatchCount})`}
                  </div>
                  <div className="text-xs mt-1" style={{ color: 'var(--text-secondary)' }}>
                    Audited {result.checkedMaterials} materials at {new Date(result.reconciledAt).toLocaleString()}
                  </div>
                </div>
              </div>

              <div className="flex items-center gap-4 text-xs font-mono">
                <div className="p-3 rounded-lg text-center min-w-[100px]" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                  <span className="block text-[10px]" style={{ color: 'var(--text-muted)' }}>MATERIALS</span>
                  <span className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>{result.checkedMaterials}</span>
                </div>
                <div className="p-3 rounded-lg text-center min-w-[100px]" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                  <span className="block text-[10px]" style={{ color: 'var(--text-muted)' }}>DISCREPANCIES</span>
                  <span
                    className={`text-base font-bold ${
                      result.mismatchCount === 0 ? 'text-emerald-500' : 'text-rose-500'
                    }`}
                  >
                    {result.mismatchCount}
                  </span>
                </div>
              </div>
            </div>

            {/* Problems list */}
            {result.problems && result.problems.length > 0 && (
              <div className="mt-6 pt-6 border-t space-y-3" style={{ borderColor: 'var(--color-danger-border)' }}>
                <div className="text-xs font-bold uppercase tracking-wider text-rose-500">
                  Identified Problems &amp; Ledger Breaches
                </div>
                <div className="overflow-x-auto rounded-lg shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--color-danger-border)' }}>
                  <table className="w-full text-left text-xs">
                    <thead className="uppercase tracking-wider border-b" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' }}>
                      <tr>
                        <th className="px-3 py-2.5">Problem Type</th>
                        <th className="px-3 py-2.5">Material</th>
                        <th className="px-3 py-2.5 text-right">Stock Qty</th>
                        <th className="px-3 py-2.5 text-right">Ledger Sum</th>
                        <th className="px-3 py-2.5 text-right">Difference</th>
                        <th className="px-3 py-2.5">Description</th>
                        <th className="px-3 py-2.5 text-center">Broken Seq</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y font-mono" style={{ borderColor: 'var(--border-base)' }}>
                      {result.problems.map((p, idx) => (
                        <tr key={idx} className="transition" style={{ color: 'var(--text-secondary)' }}>
                          <td className="px-3 py-2.5 whitespace-nowrap">
                            <span className="px-2 py-0.5 rounded text-[10px] font-bold" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}>
                              {p.problemType}
                            </span>
                          </td>
                          <td className="px-3 py-2.5 font-sans whitespace-nowrap">
                            <span className="font-mono font-medium text-amber-500">{p.materialCode}</span>
                            <span className="text-[11px] block" style={{ color: 'var(--text-muted)' }}>{p.materialName}</span>
                          </td>
                          <td className="px-3 py-2.5 text-right whitespace-nowrap" style={{ color: 'var(--text-primary)' }}>
                            {Number(p.stockQuantity).toFixed(3)}
                          </td>
                          <td className="px-3 py-2.5 text-right whitespace-nowrap" style={{ color: 'var(--text-primary)' }}>
                            {Number(p.ledgerBalance).toFixed(3)}
                          </td>
                          <td className="px-3 py-2.5 text-right font-bold text-rose-500 whitespace-nowrap">
                            {Number(p.difference).toFixed(3)}
                          </td>
                          <td className="px-3 py-2.5 font-sans text-xs" style={{ color: 'var(--text-secondary)' }}>
                            {p.description}
                          </td>
                          <td className="px-3 py-2.5 text-center" style={{ color: 'var(--text-muted)' }}>
                            {p.firstBrokenSeq ? `#${p.firstBrokenSeq}` : '—'}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            )}
          </div>
        )}

        {/* Audit History Runs */}
        <div className="space-y-3">
          <div className="flex items-center justify-between">
            <h2 className="text-base font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <History className="w-4 h-4 text-amber-500" />
              Reconciliation Run Audit History
            </h2>
            <button
              onClick={loadRuns}
              disabled={runsLoading}
              className="text-xs inline-flex items-center gap-1 transition"
              style={{ color: 'var(--text-secondary)' }}
            >
              <RefreshCw className={`w-3 h-3 ${runsLoading ? 'animate-spin' : ''}`} />
              Refresh Runs
            </button>
          </div>

          <div className="overflow-hidden rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="uppercase tracking-wider border-b" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' }}>
                  <tr>
                    <th className="px-4 py-3 font-semibold">Timestamp</th>
                    <th className="px-4 py-3 font-semibold">Status</th>
                    <th className="px-4 py-3 font-semibold text-right">Checked Materials</th>
                    <th className="px-4 py-3 font-semibold text-right">Mismatches</th>
                    <th className="px-4 py-3 font-semibold">Executed By</th>
                  </tr>
                </thead>
                <tbody className="divide-y font-mono" style={{ borderColor: 'var(--border-base)' }}>
                  {runsLoading ? (
                    <tr>
                      <td colSpan={5} className="px-4 py-8 text-center font-sans" style={{ color: 'var(--text-muted)' }}>
                        Loading reconciliation runs history...
                      </td>
                    </tr>
                  ) : runs.length === 0 ? (
                    <tr>
                      <td colSpan={5} className="px-4 py-8 text-center font-sans" style={{ color: 'var(--text-muted)' }}>
                        No previous reconciliation runs recorded. Click &quot;Run Reconciliation Check&quot; above to initiate your first audit.
                      </td>
                    </tr>
                  ) : (
                    runs.map((run) => (
                      <tr key={run.id} className="transition" style={{ color: 'var(--text-secondary)' }}>
                        <td className="px-4 py-3 font-sans whitespace-nowrap" style={{ color: 'var(--text-primary)' }}>
                          {new Date(run.runAt).toLocaleString()}
                        </td>
                        <td className="px-4 py-3 whitespace-nowrap font-sans">
                          {run.status === 'CLEAN' ? (
                            <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded text-[10px] font-semibold" style={{ background: 'var(--color-success-subtle)', color: 'var(--color-success)', border: '1px solid var(--color-success-border)' }}>
                              <CheckCircle2 className="w-3 h-3" />
                              CLEAN
                            </span>
                          ) : (
                            <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded text-[10px] font-semibold" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}>
                              <XCircle className="w-3 h-3" />
                              MISMATCHES
                            </span>
                          )}
                        </td>
                        <td className="px-4 py-3 text-right" style={{ color: 'var(--text-primary)' }}>
                          {run.checkedMaterials}
                        </td>
                        <td className="px-4 py-3 text-right">
                          <span className={run.mismatchCount === 0 ? 'text-emerald-500 font-semibold' : 'text-rose-500 font-bold'}>
                            {run.mismatchCount}
                          </span>
                        </td>
                        <td className="px-4 py-3 font-sans whitespace-nowrap" style={{ color: 'var(--text-muted)' }}>
                          {run.runBy || 'Admin'}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>

        {/* Confirmation Modal */}
        {showConfirmModal && (
          <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/50 backdrop-blur-sm animate-in fade-in">
            <div className="w-full max-w-md p-6 rounded-2xl shadow-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="flex items-center gap-3 text-amber-500">
                <AlertTriangle className="w-6 h-6" />
                <h3 className="text-lg font-bold" style={{ color: 'var(--text-primary)' }}>Initiate Reconciliation Audit?</h3>
              </div>
              <p className="text-xs leading-relaxed" style={{ color: 'var(--text-secondary)' }}>
                This operation will audit all active materials across the system. It compares physical cached balances against the immutable append-only ledger and verifies sequence chain continuity.
              </p>
              <div className="p-3 rounded-lg text-[11px]" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
                <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>Safety Guarantee:</span> Reconciliation is strictly read-only. It will NEVER modify, update, or tamper with any stock balances or ledger records.
              </div>
              <div className="flex items-center justify-end gap-3 pt-2">
                <button
                  onClick={() => setShowConfirmModal(false)}
                  className="px-3.5 py-2 text-xs font-medium rounded-lg transition"
                  style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
                >
                  Cancel
                </button>
                <button
                  onClick={handleRunReconcile}
                  className="px-4 py-2 text-xs font-semibold rounded-lg transition"
                  style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
                >
                  Confirm &amp; Run
                </button>
              </div>
            </div>
          </div>
        )}
      </div>
    </AppShell>
  );
}
