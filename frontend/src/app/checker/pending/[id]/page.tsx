'use client';

import React, { useEffect, useState, useCallback, useRef } from 'react';
import { useParams, useRouter } from 'next/navigation';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { checksApi } from '@/lib/checksApi';
import { CheckDetail, CheckItemInput, SubmitInspectionPayload } from '@/types/checks';
import { RequestTypeBadge, RequestStatusBadge } from '@/components/common/RequestBadges';
import {
  ArrowLeft, Loader2, AlertCircle, CheckCircle2, XCircle,
  Package, Truck, User, Calendar, FileText, Info, ShieldAlert,
  ClipboardCheck, AlertTriangle, CopyCheck,
} from 'lucide-react';

const fmt = (d?: string) =>
  d ? new Date(d).toLocaleString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

// ── Confirmation Dialog ──────────────────────────────────────────────────────
function ConfirmDialog({
  result,
  remarks,
  items,
  detail,
  itemInputs,
  onConfirm,
  onCancel,
  submitting,
}: {
  result: 'ACCEPTED' | 'REJECTED';
  remarks: string;
  items: CheckDetail['items'];
  detail: CheckDetail;
  itemInputs: Record<string, { actualQty: string; remarks: string }>;
  onConfirm: () => void;
  onCancel: () => void;
  submitting: boolean;
}) {
  const isAccepted = result === 'ACCEPTED';
  const variances = items.filter((item) => {
    const inp = itemInputs[item.id];
    if (!inp || inp.actualQty === '') return false;
    return parseFloat(inp.actualQty) !== item.requestedQuantity;
  });

  return (
    <div className="fixed inset-0 z-50 bg-black/60 backdrop-blur-sm flex items-center justify-center p-4">
      <div className="w-full max-w-md rounded-2xl shadow-2xl overflow-hidden" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="p-5 border-b flex items-center gap-3" style={{ borderColor: 'var(--border-base)' }}>
          <div className={`w-10 h-10 rounded-xl flex items-center justify-center ${isAccepted ? 'bg-emerald-500/20' : 'bg-rose-500/20'}`}>
            {isAccepted ? <CheckCircle2 className="w-5 h-5 text-emerald-500" /> : <XCircle className="w-5 h-5 text-rose-500" />}
          </div>
          <div>
            <h3 className="text-sm font-bold" style={{ color: 'var(--text-primary)' }}>
              Confirm {isAccepted ? 'Acceptance' : 'Rejection'}
            </h3>
            <p className="text-xs" style={{ color: 'var(--text-muted)' }}>{detail.requestNo}</p>
          </div>
        </div>
        <div className="p-5 space-y-4">
          {/* Item summary */}
          <div className="space-y-1 max-h-40 overflow-y-auto">
            {items.map((item) => {
              const inp = itemInputs[item.id];
              const actual = inp?.actualQty !== '' && inp?.actualQty ? parseFloat(inp.actualQty) : undefined;
              const variance = actual !== undefined ? actual - item.requestedQuantity : undefined;
              return (
                <div key={item.id} className="flex items-center justify-between text-xs">
                  <span className="truncate max-w-[180px]" style={{ color: 'var(--text-secondary)' }}>{item.materialName}</span>
                  <span className="flex items-center gap-2 shrink-0">
                    <span style={{ color: 'var(--text-muted)' }}>{item.requestedQuantity} {item.unitAbbreviation}</span>
                    {actual !== undefined && (
                      <span className={variance === 0 ? 'text-emerald-500' : variance! < 0 ? 'text-rose-500' : 'text-amber-500'}>
                        → {actual} {item.unitAbbreviation}
                        {variance !== 0 && ` (${variance! > 0 ? '+' : ''}${variance?.toFixed(2)})`}
                      </span>
                    )}
                  </span>
                </div>
              );
            })}
          </div>
          {variances.length > 0 && (
            <div className="p-3 rounded-xl bg-amber-500/10 border border-amber-500/20 text-xs text-amber-600 dark:text-amber-300 flex items-start gap-2">
              <AlertTriangle className="w-3.5 h-3.5 shrink-0 mt-0.5" />
              {variances.length} item{variances.length !== 1 ? 's' : ''} have quantity variances.
            </div>
          )}
          {remarks && (
            <div className="text-xs italic rounded-xl p-3" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
              Remarks: "{remarks}"
            </div>
          )}
        </div>
        <div className="p-5 border-t flex gap-3" style={{ borderColor: 'var(--border-base)' }}>
          <button
            onClick={onCancel}
            disabled={submitting}
            className="flex-1 py-3 rounded-xl text-sm font-semibold disabled:opacity-50 transition-all"
            style={{
              background: 'var(--bg-elevated)',
              border: '1px solid var(--border-base)',
              color: 'var(--text-secondary)',
            }}
          >
            Go Back
          </button>
          <button
            onClick={onConfirm}
            disabled={submitting}
            className={`flex-1 py-3 rounded-xl text-sm font-bold flex items-center justify-center gap-2 disabled:opacity-50 transition-all ${
              isAccepted ? 'bg-emerald-600 hover:bg-emerald-500 text-white' : 'bg-rose-600 hover:bg-rose-500 text-white'
            }`}
          >
            {submitting ? <Loader2 className="w-4 h-4 animate-spin" /> : isAccepted ? <CheckCircle2 className="w-4 h-4" /> : <XCircle className="w-4 h-4" />}
            {submitting ? 'Submitting…' : `Confirm ${result}`}
          </button>
        </div>
      </div>
    </div>
  );
}

export default function InspectionDetailPage() {
  const params = useParams();
  const router = useRouter();
  const id = params?.id as string;

  const [detail, setDetail] = useState<CheckDetail | null>(null);
  const [nextPendingId, setNextPendingId] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  // Form state
  const [result, setResult] = useState<'ACCEPTED' | 'REJECTED' | ''>('');
  const [overallRemarks, setOverallRemarks] = useState('');
  const [itemInputs, setItemInputs] = useState<Record<string, { actualQty: string; remarks: string }>>({});
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [submitSuccess, setSubmitSuccess] = useState(false);
  const [showConfirm, setShowConfirm] = useState(false);

  const fetchDetail = useCallback(async () => {
    if (!id) return;
    try {
      setLoading(true);
      setError('');
      const d = await checksApi.getDetail(id);
      setDetail(d);
      const initial: Record<string, { actualQty: string; remarks: string }> = {};
      d.items.forEach((item) => {
        initial[item.id] = {
          actualQty: item.actualQuantity !== undefined ? String(item.actualQuantity) : '',
          remarks: item.remarks || '',
        };
      });
      setItemInputs(initial);
      // Pre-fetch next pending item so we can show "Next" on success screen
      try {
        const pending = await checksApi.getPending({ page: 1, pageSize: 5 });
        const others = pending.items.filter((p) => p.id !== id);
        setNextPendingId(others[0]?.id ?? null);
      } catch (_) {}
    } catch (e: any) {
      if (e.response?.status === 403) setError('You are not allowed to inspect this request (segregation of duty: you created it).');
      else if (e.response?.status === 404) setError('Request not found or no longer pending inspection.');
      else setError(e.response?.data?.message || 'Failed to load inspection details.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { fetchDetail(); }, [fetchDetail]);

  const updateItem = (itemId: string, field: 'actualQty' | 'remarks', value: string) => {
    setItemInputs((prev) => ({ ...prev, [itemId]: { ...prev[itemId], [field]: value } }));
  };

  const matchRequested = (itemId: string, qty: number) => {
    updateItem(itemId, 'actualQty', String(qty));
  };

  const matchAllRequested = () => {
    if (!detail) return;
    const updated = { ...itemInputs };
    detail.items.forEach((item) => {
      updated[item.id] = { ...updated[item.id], actualQty: String(item.requestedQuantity) };
    });
    setItemInputs(updated);
  };

  const handleSubmitClick = () => {
    if (!detail || !result) return;
    setSubmitError('');
    if (result === 'REJECTED' && !overallRemarks.trim()) {
      setSubmitError('Please provide a reason for rejection in the remarks field.');
      return;
    }
    setShowConfirm(true);
  };

  const doSubmit = async () => {
    if (!detail || !result) return;
    setSubmitError('');

    const items: CheckItemInput[] = detail.items.map((item) => {
      const inp = itemInputs[item.id] ?? { actualQty: '', remarks: '' };
      const actualQty = inp.actualQty !== '' ? parseFloat(inp.actualQty) : undefined;
      return {
        requestItemId: item.id,
        actualQuantity: isNaN(actualQty as number) ? undefined : actualQty,
        remarks: inp.remarks.trim() || undefined,
      };
    });

    const payload: SubmitInspectionPayload = {
      result,
      remarks: overallRemarks.trim() || undefined,
      items,
    };

    try {
      setSubmitting(true);
      setShowConfirm(false);
      await checksApi.submitInspection(id, payload);
      setSubmitSuccess(true);
    } catch (e: any) {
      if (e.response?.status === 409) setSubmitError('Conflict: this request was already updated. Please go back and refresh.');
      else if (e.response?.status === 422 || e.response?.status === 400) {
        const msgs = e.response?.data?.errors ? Object.values(e.response.data.errors).flat().join(' ') : e.response?.data?.message;
        setSubmitError(msgs || 'Validation failed. Please check your inputs.');
      } else setSubmitError(e.response?.data?.message || 'Failed to submit inspection.');
    } finally {
      setSubmitting(false);
    }
  };

  // ── Success screen ──────────────────────────────────────────────────────────
  if (submitSuccess) {
    const isAccepted = result === 'ACCEPTED';
    return (
      <AppShell allowedRoles={['CHECKER', 'ADMIN']} pageTitle="Inspection Submitted">
        <div className="max-w-lg mx-auto py-16 flex flex-col items-center gap-6 text-center">
          <div className={`w-20 h-20 rounded-full flex items-center justify-center ${isAccepted ? 'bg-emerald-500/20 border border-emerald-500/30' : 'bg-rose-500/20 border border-rose-500/30'}`}>
            {isAccepted ? <CheckCircle2 className="w-10 h-10 text-emerald-400" /> : <XCircle className="w-10 h-10 text-rose-400" />}
          </div>
          <div>
            <h2 className="text-xl font-bold mb-2" style={{ color: 'var(--text-primary)' }}>Inspection {isAccepted ? 'Accepted' : 'Rejected'}</h2>
            <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>
              {isAccepted ? 'Request forwarded to Manager for approval.' : 'Employee will be notified of rejection.'}
            </p>
            {detail && <p className="text-xs mt-2 font-mono" style={{ color: 'var(--text-muted)' }}>{detail.requestNo}</p>}
          </div>
          <div className="flex flex-col sm:flex-row gap-3 w-full max-w-xs">
            {nextPendingId && (
              <Link href={`/checker/pending/${nextPendingId}`}
                className="flex-1 py-3 px-4 rounded-xl font-bold text-sm text-center transition-colors"
                style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}>
                Next Pending →
              </Link>
            )}
            <Link href="/checker/pending"
              className="flex-1 py-3 px-4 rounded-xl font-semibold text-sm text-center transition-colors"
              style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}>
              Back to Queue
            </Link>
          </div>
        </div>
      </AppShell>
    );
  }

  if (loading) return (
    <AppShell allowedRoles={['CHECKER', 'ADMIN']} pageTitle="Loading…">
      <div className="flex items-center justify-center py-24 gap-2" style={{ color: 'var(--text-secondary)' }}>
        <Loader2 className="w-5 h-5 animate-spin" /> Loading inspection details…
      </div>
    </AppShell>
  );

  if (error) return (
    <AppShell allowedRoles={['CHECKER', 'ADMIN']} pageTitle="Error">
      <div className="max-w-lg mx-auto py-16 space-y-4">
        <div className="p-5 rounded-2xl bg-rose-500/10 border border-rose-500/20 flex items-start gap-3">
          <ShieldAlert className="w-5 h-5 text-rose-400 shrink-0 mt-0.5" />
          <p className="text-sm text-rose-300">{error}</p>
        </div>
        <Link href="/checker/pending" className="flex items-center gap-2 text-sm transition-colors hover:underline" style={{ color: 'var(--color-primary)' }}>
          <ArrowLeft className="w-4 h-4" /> Back to Queue
        </Link>
      </div>
    </AppShell>
  );

  if (!detail) return null;

  const alreadyInspected = !!detail.inspection;
  const isReadOnly = alreadyInspected;

  return (
    <>
      {/* Confirmation Dialog */}
      {showConfirm && detail && (
        <ConfirmDialog
          result={result as 'ACCEPTED' | 'REJECTED'}
          remarks={overallRemarks}
          items={detail.items}
          detail={detail}
          itemInputs={itemInputs}
          onConfirm={doSubmit}
          onCancel={() => setShowConfirm(false)}
          submitting={submitting}
        />
      )}

      <AppShell allowedRoles={['CHECKER', 'ADMIN']} pageTitle={detail.requestNo} pageSubtitle="Physical Inspection Form">
        <div className="max-w-4xl mx-auto space-y-6 pb-40">
          {/* Back + Header */}
          <div className="flex items-center gap-3">
            <Link href="/checker/pending" className="p-2.5 min-h-[44px] min-w-[44px] rounded-xl transition-all flex items-center justify-center" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}>
              <ArrowLeft className="w-4 h-4" />
            </Link>
            <div className="flex items-center gap-3 flex-wrap">
              <span className="text-lg font-bold font-mono" style={{ color: 'var(--text-primary)' }}>{detail.requestNo}</span>
              <RequestTypeBadge type={detail.requestType} />
              <RequestStatusBadge status={detail.status} />
            </div>
          </div>

          {/* Already Inspected Banner */}
          {alreadyInspected && (
            <div className={`p-4 rounded-2xl flex items-start gap-3 ${detail.inspection!.result === 'ACCEPTED' ? 'bg-emerald-500/10 border border-emerald-500/20' : 'bg-rose-500/10 border border-rose-500/20'}`}>
              {detail.inspection!.result === 'ACCEPTED' ? <CheckCircle2 className="w-5 h-5 text-emerald-400 shrink-0 mt-0.5" /> : <XCircle className="w-5 h-5 text-rose-400 shrink-0 mt-0.5" />}
              <div>
                <p className={`text-sm font-semibold ${detail.inspection!.result === 'ACCEPTED' ? 'text-emerald-300' : 'text-rose-300'}`}>
                  Already {detail.inspection!.result} by {detail.inspection!.checkedByName}
                </p>
                <p className="text-xs mt-0.5" style={{ color: 'var(--text-muted)' }}>{fmt(detail.inspection!.checkedAt)}</p>
                {detail.inspection!.remarks && <p className="text-xs mt-1 italic" style={{ color: 'var(--text-secondary)' }}>"{detail.inspection!.remarks}"</p>}
              </div>
            </div>
          )}

          {/* Request Info Card */}
          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-xs font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Request Information</h3>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs">
              <InfoRow icon={User} label="Requested By" value={detail.requestedByName} />
              <InfoRow icon={Calendar} label="Requested At" value={fmt(detail.requestedAt)} />
              {detail.supplierName && <InfoRow icon={Package} label="Supplier" value={detail.supplierName} />}
              {detail.destination && <InfoRow icon={FileText} label="Destination" value={detail.destination} />}
              {detail.vehicleNumber && <InfoRow icon={Truck} label="Vehicle" value={`${detail.vehicleNumber}${detail.driverName ? ` · ${detail.driverName}` : ''}`} />}
              {detail.reason && <InfoRow icon={FileText} label="Reason" value={detail.reason} />}
            </div>
          </div>

          {/* Items Table */}
          <div className="rounded-2xl overflow-hidden" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="px-5 py-4 border-b flex items-center gap-2" style={{ borderColor: 'var(--border-base)' }}>
              <ClipboardCheck className="w-4 h-4 text-amber-500" />
              <h3 className="text-sm font-bold" style={{ color: 'var(--text-primary)' }}>Material Items</h3>
              <span className="ml-auto text-xs" style={{ color: 'var(--text-muted)' }}>{detail.items.length} item{detail.items.length !== 1 ? 's' : ''}</span>
              {!isReadOnly && (
                <button
                  onClick={matchAllRequested}
                  className="flex items-center gap-1.5 min-h-[36px] px-3 py-1.5 rounded-xl text-xs font-semibold hover:border-amber-500/40 transition-all"
                  style={{
                    background: 'var(--bg-elevated)',
                    border: '1px solid var(--border-base)',
                    color: 'var(--text-secondary)',
                  }}
                  title="Set all actual quantities to match requested"
                >
                  <CopyCheck className="w-3.5 h-3.5" />
                  Match All
                </button>
              )}
            </div>
            <div className="overflow-x-auto">
              <table className="w-full text-xs">
                <thead>
                  <tr className="border-b" style={{ background: 'var(--bg-elevated)', borderColor: 'var(--border-base)' }}>
                    <th className="px-4 py-3 text-left text-[10px] font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Material</th>
                    <th className="px-4 py-3 text-right text-[10px] font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Requested</th>
                    <th className="px-4 py-3 text-right text-[10px] font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Actual Qty</th>
                    {!isReadOnly && <th className="px-4 py-3 text-[10px] font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Notes</th>}
                    {isReadOnly && (
                      <>
                        <th className="px-4 py-3 text-right text-[10px] font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Variance</th>
                        <th className="px-4 py-3 text-[10px] font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Remarks</th>
                      </>
                    )}
                  </tr>
                </thead>
                <tbody className="divide-y" style={{ borderColor: 'var(--border-base)' }}>
                  {detail.items.map((item) => {
                    const inp = itemInputs[item.id] ?? { actualQty: '', remarks: '' };
                    const actualNum = inp.actualQty !== '' ? parseFloat(inp.actualQty) : undefined;
                    const variance = actualNum !== undefined ? actualNum - item.requestedQuantity : undefined;
                    const varColor = variance === undefined ? '' : variance < 0 ? 'text-rose-500' : variance > 0 ? 'text-amber-500' : 'text-emerald-500';

                    return (
                      <tr key={item.id} className="transition-colors hover:opacity-90" style={{ borderBottom: '1px solid var(--border-base)' }}>
                        <td className="px-4 py-3">
                          <div className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.materialName}</div>
                          <div className="font-mono text-[10px]" style={{ color: 'var(--text-muted)' }}>{item.materialCode}</div>
                          {item.stockWarning && (
                            <span className="inline-flex items-center gap-0.5 text-[9px] text-amber-500 mt-0.5">
                              <AlertTriangle className="w-2.5 h-2.5" /> Low stock
                            </span>
                          )}
                        </td>
                        <td className="px-4 py-3 text-right font-mono whitespace-nowrap" style={{ color: 'var(--text-secondary)' }}>
                          {item.requestedQuantity} <span style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                        </td>
                        {!isReadOnly ? (
                          <>
                            <td className="px-4 py-3">
                              <div className="flex items-center gap-1 justify-end">
                                <input
                                  type="number"
                                  min="0"
                                  step="any"
                                  value={inp.actualQty}
                                  onChange={(e) => updateItem(item.id, 'actualQty', e.target.value)}
                                  placeholder={String(item.requestedQuantity)}
                                  className="w-24 min-h-[44px] px-2 py-1.5 rounded-lg text-right focus:border-amber-500 outline-none text-xs transition-colors"
                                  style={{
                                    background: 'var(--input-bg)',
                                    border: '1px solid var(--input-border)',
                                    color: 'var(--input-text)',
                                  }}
                                />
                                <span className="text-[10px] w-6" style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                              </div>
                              <div className="flex items-center justify-end gap-2 mt-1">
                                {variance !== undefined && (
                                  <span className={`text-[10px] font-semibold ${varColor}`}>
                                    {variance > 0 ? '+' : ''}{variance.toFixed(2)}
                                  </span>
                                )}
                                <button
                                  onClick={() => matchRequested(item.id, item.requestedQuantity)}
                                  className="text-[10px] text-amber-600 dark:text-amber-400 hover:underline transition-colors"
                                  title="Set to requested quantity"
                                >
                                  Match
                                </button>
                              </div>
                            </td>
                            <td className="px-4 py-3">
                              <input
                                type="text"
                                value={inp.remarks}
                                onChange={(e) => updateItem(item.id, 'remarks', e.target.value)}
                                placeholder="Notes…"
                                className="w-full min-h-[44px] px-2 py-1.5 rounded-lg focus:border-amber-500 outline-none text-xs transition-colors"
                                style={{
                                  background: 'var(--input-bg)',
                                  border: '1px solid var(--input-border)',
                                  color: 'var(--input-text)',
                                }}
                              />
                            </td>
                          </>
                        ) : (
                          <>
                            <td className="px-4 py-3 text-right font-mono whitespace-nowrap">
                              {item.actualQuantity !== undefined
                                ? <span style={{ color: 'var(--text-primary)' }}>{item.actualQuantity} <span style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span></span>
                                : <span style={{ color: 'var(--text-muted)' }}>—</span>}
                            </td>
                            <td className="px-4 py-3 italic" style={{ color: 'var(--text-muted)' }}>{item.remarks || '—'}</td>
                          </>
                        )}
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>

          {/* Submit Error */}
          {submitError && (
            <div className="p-3 rounded-xl bg-rose-500/10 border border-rose-500/20 flex items-start gap-2 text-xs text-rose-600 dark:text-rose-300">
              <AlertCircle className="w-3.5 h-3.5 shrink-0 mt-0.5" /> {submitError}
            </div>
          )}
        </div>

        {/* ── Sticky bottom action bar (not shown if already inspected) ── */}
        {!isReadOnly && (
          <div className="fixed bottom-0 left-0 right-0 z-40 backdrop-blur-xl border-t p-4 lg:pl-72 shadow-2xl" style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-base)' }}>
            <div className="max-w-4xl mx-auto">
              {/* Result selection */}
              <div className="flex gap-3 mb-3">
                <button
                  type="button"
                  onClick={() => setResult('ACCEPTED')}
                  className={`flex-1 flex items-center justify-center gap-2 min-h-[48px] py-3 rounded-xl border text-sm font-bold transition-all ${
                    result === 'ACCEPTED'
                      ? 'bg-emerald-500/20 border-emerald-500 text-emerald-600 dark:text-emerald-300'
                      : 'hover:border-emerald-500/50'
                  }`}
                  style={result !== 'ACCEPTED' ? { background: 'var(--bg-elevated)', borderColor: 'var(--border-base)', color: 'var(--text-secondary)' } : undefined}
                >
                  <CheckCircle2 className="w-4 h-4" /> ACCEPT
                </button>
                <button
                  type="button"
                  onClick={() => setResult('REJECTED')}
                  className={`flex-1 flex items-center justify-center gap-2 min-h-[48px] py-3 rounded-xl border text-sm font-bold transition-all ${
                    result === 'REJECTED'
                      ? 'bg-rose-500/20 border-rose-500 text-rose-600 dark:text-rose-300'
                      : 'hover:border-rose-500/50'
                  }`}
                  style={result !== 'REJECTED' ? { background: 'var(--bg-elevated)', borderColor: 'var(--border-base)', color: 'var(--text-secondary)' } : undefined}
                >
                  <XCircle className="w-4 h-4" /> REJECT
                </button>
              </div>
              {/* Remarks */}
              <div className="flex gap-3">
                <input
                  type="text"
                  value={overallRemarks}
                  onChange={(e) => setOverallRemarks(e.target.value)}
                  placeholder={result === 'REJECTED' ? 'Rejection reason (required)…' : 'Overall remarks (optional)…'}
                  className="flex-1 min-h-[48px] px-3 py-2.5 rounded-xl text-xs focus:border-amber-500 outline-none transition-colors"
                  style={{
                    background: 'var(--input-bg)',
                    border: '1px solid var(--input-border)',
                    color: 'var(--input-text)',
                  }}
                />
                <button
                  onClick={handleSubmitClick}
                  disabled={!result || submitting}
                  className={`min-h-[48px] px-6 rounded-xl font-bold text-sm flex items-center gap-2 transition-all ${
                    !result || submitting
                      ? 'opacity-40 cursor-not-allowed text-white bg-slate-500'
                      : result === 'ACCEPTED'
                      ? 'bg-emerald-600 hover:bg-emerald-500 text-white'
                      : 'bg-rose-600 hover:bg-rose-500 text-white'
                  }`}
                >
                  {submitting ? <Loader2 className="w-4 h-4 animate-spin" /> : result === 'ACCEPTED' ? <CheckCircle2 className="w-4 h-4" /> : <XCircle className="w-4 h-4" />}
                  Submit
                </button>
              </div>
              {result === 'ACCEPTED' && (
                <p className="text-[10px] text-cyan-600 dark:text-cyan-400 mt-1.5 flex items-center gap-1">
                  <Info className="w-3 h-3" /> Accepts will forward request to Manager.
                </p>
              )}
            </div>
          </div>
        )}
      </AppShell>
    </>
  );
}

function InfoRow({ icon: Icon, label, value }: { icon: React.FC<any>; label: string; value: string }) {
  return (
    <div className="flex items-start gap-2 text-xs">
      <Icon className="w-3.5 h-3.5 shrink-0 mt-0.5" style={{ color: 'var(--text-muted)' }} />
      <span className="shrink-0" style={{ color: 'var(--text-muted)' }}>{label}:</span>
      <span className="font-medium" style={{ color: 'var(--text-primary)' }}>{value}</span>
    </div>
  );
}
