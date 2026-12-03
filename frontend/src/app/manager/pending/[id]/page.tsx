'use client';

import React, { useEffect, useState } from 'react';
import { useParams, useRouter } from 'next/navigation';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { approvalsApi } from '@/lib/approvalsApi';
import { ApprovalDetail, PendingApproval } from '@/types/approvals';
import { RequestStatusBadge, RequestTypeBadge } from '@/components/common/RequestBadges';
import { StatusTimeline } from '@/components/requests/StatusTimeline';
import {
  ArrowLeft, Loader2, AlertCircle, CheckCircle2, XCircle,
  Package, Truck, User, Info, AlertTriangle, ShieldCheck,
  ClipboardCheck, Clock, ArrowRight, CornerDownRight,
} from 'lucide-react';

const fmt = (d?: string | null) =>
  d ? new Date(d).toLocaleString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

const Field = ({ label, value }: { label: string; value?: string | null }) => (
  <div>
    <dt className="text-[11px] font-semibold text-slate-500 uppercase tracking-wider">{label}</dt>
    <dd className="mt-0.5 text-sm text-white">{value || '—'}</dd>
  </div>
);

interface ConfirmModalProps {
  isOpen: boolean;
  action: 'APPROVED' | 'REJECTED';
  requestNo: string;
  hasVariance: boolean;
  totalVarianceQty: number;
  remarks: string;
  onConfirm: () => void;
  onCancel: () => void;
  submitting: boolean;
}

function ConfirmModal({
  isOpen,
  action,
  requestNo,
  hasVariance,
  totalVarianceQty,
  remarks,
  onConfirm,
  onCancel,
  submitting,
}: ConfirmModalProps) {
  if (!isOpen) return null;
  const isApprove = action === 'APPROVED';

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm">
      <div className="w-full max-w-md p-6 rounded-3xl shadow-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="flex items-center gap-3">
          <div className={`p-2.5 rounded-2xl ${isApprove ? 'bg-emerald-500/20 text-emerald-500' : 'bg-rose-500/20 text-rose-500'}`}>
            {isApprove ? <ShieldCheck className="w-6 h-6" /> : <XCircle className="w-6 h-6" />}
          </div>
          <div>
            <h3 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>
              {isApprove ? 'Confirm Authorization' : 'Confirm Rejection'}
            </h3>
            <p className="text-xs font-mono" style={{ color: 'var(--text-muted)' }}>{requestNo}</p>
          </div>
        </div>

        {isApprove ? (
          <div className="space-y-3">
            <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>
              You are authorizing this request. It will immediately advance to <span className="text-emerald-600 dark:text-emerald-400 font-semibold">READY_FOR_GATE</span> and notify gate security operators.
            </p>
            {hasVariance && (
              <div className="p-3 rounded-xl bg-amber-500/10 border border-amber-500/30 text-amber-600 dark:text-amber-300 text-xs flex items-start gap-2">
                <AlertTriangle className="w-4 h-4 flex-shrink-0 mt-0.5" />
                <div>
                  <span className="font-bold">Variance Warning: </span>
                  This request has item quantity variance totaling {totalVarianceQty} units compared to the original request.
                </div>
              </div>
            )}
            {remarks && (
              <div className="p-2.5 rounded-xl text-xs" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
                <span className="font-medium" style={{ color: 'var(--text-muted)' }}>Remarks: </span>
                {remarks}
              </div>
            )}
          </div>
        ) : (
          <div className="space-y-3">
            <p className="text-xs text-rose-600 dark:text-rose-300">
              You are rejecting this request. It will transition to <span className="font-semibold text-rose-600 dark:text-rose-400">REJECTED_APPROVAL</span> and the requester will be notified with your remarks.
            </p>
            <div className="p-2.5 rounded-xl text-xs" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
              <span className="font-medium" style={{ color: 'var(--text-muted)' }}>Rejection Reason: </span>
              {remarks}
            </div>
          </div>
        )}

        <div className="flex gap-2 justify-end pt-2">
          <button
            type="button"
            disabled={submitting}
            onClick={onCancel}
            className="px-4 py-2.5 rounded-xl text-xs font-semibold transition-colors min-h-[48px]"
            style={{
              background: 'var(--bg-elevated)',
              border: '1px solid var(--border-base)',
              color: 'var(--text-secondary)',
            }}
          >
            Go Back
          </button>
          <button
            type="button"
            disabled={submitting}
            onClick={onConfirm}
            className={`flex items-center gap-2 px-5 py-2.5 rounded-xl text-xs font-bold text-white transition-all disabled:opacity-50 min-h-[48px] ${
              isApprove
                ? 'bg-emerald-600 hover:bg-emerald-500'
                : 'bg-rose-600 hover:bg-rose-500'
            }`}
          >
            {submitting ? <Loader2 className="w-4 h-4 animate-spin" /> : isApprove ? <ShieldCheck className="w-4 h-4" /> : <XCircle className="w-4 h-4" />}
            {isApprove ? 'Yes, Authorize Request' : 'Yes, Reject Request'}
          </button>
        </div>
      </div>
    </div>
  );
}

export default function ApprovalDetailPage() {
  const { id } = useParams<{ id: string }>();
  const router = useRouter();
  const [detail, setDetail] = useState<ApprovalDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [remarks, setRemarks] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [actionError, setActionError] = useState('');
  const [modalAction, setModalAction] = useState<'APPROVED' | 'REJECTED' | null>(null);
  const [successResult, setSuccessResult] = useState<{ action: string; requestNo: string; nextPendingId?: string } | null>(null);

  useEffect(() => {
    approvalsApi.getDetail(id)
      .then(setDetail)
      .catch((e) => setError(e.response?.data?.message || 'Request not found.'))
      .finally(() => setLoading(false));
  }, [id]);

  const handleOpenModal = (act: 'APPROVED' | 'REJECTED') => {
    setActionError('');
    if (act === 'REJECTED') {
      if (!remarks.trim() || remarks.trim().length < 5) {
        setActionError('Remarks are required when rejecting (minimum 5 characters).');
        return;
      }
    }
    setModalAction(act);
  };

  const handleExecuteDecision = async () => {
    if (!detail || !modalAction) return;

    try {
      setSubmitting(true);
      setActionError('');

      await approvalsApi.submitDecision(id, {
        action: modalAction,
        remarks: remarks.trim() || undefined,
        rowVersion: detail.rowVersion,
      });

      // Find next pending request
      let nextId: string | undefined;
      try {
        const nextList = await approvalsApi.getPending({ pageSize: 1 });
        if (nextList.items.length > 0 && nextList.items[0].id !== id) {
          nextId = nextList.items[0].id;
        }
      } catch {}

      setSuccessResult({
        action: modalAction,
        requestNo: detail.requestNo,
        nextPendingId: nextId,
      });
      setModalAction(null);
    } catch (e: any) {
      setActionError(e.response?.data?.message || 'Decision submission failed. Please try again.');
      setModalAction(null);
    } finally {
      setSubmitting(false);
    }
  };

  if (loading) return (
    <AppShell allowedRoles={['MANAGER', 'ADMIN']} pageTitle="Review Request">
      <div className="flex items-center justify-center py-20 gap-2 text-sm" style={{ color: 'var(--text-secondary)' }}>
        <Loader2 className="w-5 h-5 animate-spin" /> Loading request details…
      </div>
    </AppShell>
  );

  if (error || !detail) return (
    <AppShell allowedRoles={['MANAGER', 'ADMIN']} pageTitle="Review Request">
      <div className="p-5 rounded-2xl bg-rose-500/10 border border-rose-500/20 text-rose-300 flex items-start gap-2 text-sm max-w-xl mx-auto my-12">
        <AlertCircle className="w-5 h-5 flex-shrink-0 mt-0.5" />
        <div>
          <h4 className="font-bold">Unable to load request</h4>
          <p className="mt-1 text-xs">{error || 'Request not found.'}</p>
          <Link href="/manager/pending" className="mt-3 inline-flex items-center gap-1 text-xs text-rose-400 underline font-semibold">
            Return to Pending Approvals Queue
          </Link>
        </div>
      </div>
    </AppShell>
  );

  // Success view
  if (successResult) {
    const isApprove = successResult.action === 'APPROVED';
    return (
      <AppShell allowedRoles={['MANAGER', 'ADMIN']} pageTitle="Decision Submitted">
        <div className="max-w-md mx-auto my-12 p-8 rounded-3xl text-center space-y-5 shadow-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className={`w-14 h-14 mx-auto rounded-full flex items-center justify-center ${
            isApprove ? 'bg-emerald-500/20 text-emerald-500' : 'bg-rose-500/20 text-rose-500'
          }`}>
            {isApprove ? <ShieldCheck className="w-8 h-8" /> : <XCircle className="w-8 h-8" />}
          </div>
          <div>
            <h3 className="text-xl font-bold" style={{ color: 'var(--text-primary)' }}>
              {isApprove ? 'Request Authorized!' : 'Request Rejected'}
            </h3>
            <p className="text-xs mt-1 font-mono" style={{ color: 'var(--text-muted)' }}>{successResult.requestNo}</p>
          </div>
          <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>
            {isApprove
              ? 'Status advanced to READY_FOR_GATE. Gate operators and the requester have been notified.'
              : 'Status moved to REJECTED_APPROVAL. The requester has been notified with your remarks.'}
          </p>
          <div className="flex flex-col gap-2 pt-2">
            {successResult.nextPendingId ? (
              <Link
                href={`/manager/pending/${successResult.nextPendingId}`}
                className="w-full flex items-center justify-center gap-2 py-3 rounded-xl bg-emerald-600 hover:bg-emerald-500 text-white font-bold text-xs transition-colors min-h-[48px]"
              >
                Next Pending Request <ArrowRight className="w-4 h-4" />
              </Link>
            ) : (
              <p className="text-xs italic pb-1" style={{ color: 'var(--text-muted)' }}>Queue is clear! No more requests waiting.</p>
            )}
            <Link
              href="/manager/pending"
              className="w-full flex items-center justify-center gap-2 py-3 rounded-xl text-xs font-semibold transition-colors min-h-[48px]"
              style={{
                background: 'var(--bg-elevated)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-secondary)',
              }}
            >
              Back to Pending Queue
            </Link>
          </div>
        </div>
      </AppShell>
    );
  }

  const isIN = detail.requestType === 'IN';
  const isPendingApproval = detail.status === 'PENDING_APPROVAL';

  return (
    <AppShell
      allowedRoles={['MANAGER', 'ADMIN']}
      pageTitle={`Review ${detail.requestNo}`}
      pageSubtitle={`${detail.requestType} Material Transfer Authorization`}
    >
      <div className="max-w-4xl mx-auto space-y-6 pb-24">
        {/* Back Link */}
        <Link
          href="/manager/pending"
          className="inline-flex items-center gap-1.5 text-xs transition-colors hover:opacity-80"
          style={{ color: 'var(--text-muted)' }}
        >
          <ArrowLeft className="w-3.5 h-3.5" /> Back to Pending Approvals
        </Link>

        {actionError && (
          <div className="p-4 rounded-2xl bg-rose-500/10 border border-rose-500/20 text-rose-600 dark:text-rose-300 text-xs flex items-center gap-2">
            <AlertCircle className="w-4 h-4 flex-shrink-0" /> {actionError}
          </div>
        )}

        {/* Header Banner */}
        <div className={`p-6 rounded-3xl border ${isIN ? 'bg-cyan-500/10 border-cyan-500/20' : 'bg-orange-500/10 border-orange-500/20'}`}>
          <div className="flex items-start justify-between flex-wrap gap-3 mb-4">
            <div className="flex items-center gap-3">
              <RequestTypeBadge type={detail.requestType} />
              <span className="font-mono text-xl font-black" style={{ color: 'var(--text-primary)' }}>{detail.requestNo}</span>
            </div>
            <RequestStatusBadge status={detail.status} />
          </div>
          <dl className="grid grid-cols-2 sm:grid-cols-4 gap-4">
            <Field label="Requested By" value={detail.requestedByName} />
            <Field label="Requested At" value={fmt(detail.requestedAt)} />
            <Field label="Submitted At" value={fmt(detail.submittedAt)} />
            <Field label="Status" value={detail.status} />
          </dl>
        </div>

        {/* Physical Inspection Verified Panel */}
        {detail.inspection && (
          <div className="p-5 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid rgba(245, 158, 11, 0.4)' }}>
            <div className="flex items-center justify-between">
              <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                <ClipboardCheck className="w-4 h-4 text-amber-500" />
                Physical Inspection Verified
              </h3>
              <span className="inline-flex items-center gap-1 text-[11px] font-bold px-2 py-0.5 rounded-full bg-emerald-500/15 text-emerald-600 dark:text-emerald-300 border border-emerald-500/30">
                <CheckCircle2 className="w-3 h-3" />
                {detail.inspection.result}
              </span>
            </div>
            <dl className="grid grid-cols-2 sm:grid-cols-3 gap-3 text-xs">
              <Field label="Inspector" value={detail.inspection.checkedByName} />
              <Field label="Inspected At" value={fmt(detail.inspection.checkedAt)} />
              <Field
                label="Physical Check Remarks"
                value={detail.inspection.remarks || 'No notes provided by inspector'}
              />
            </dl>
          </div>
        )}

        {/* Logistics & Reason */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Truck className="w-4 h-4 text-cyan-600 dark:text-cyan-400" /> Logistics
            </h3>
            <dl className="space-y-3">
              {isIN ? (
                <Field label="Supplier" value={detail.supplierName} />
              ) : (
                <Field label="Destination" value={detail.destination} />
              )}
              <Field label="Vehicle" value={detail.vehicleNumber} />
              <Field label="Driver" value={detail.driverName} />
            </dl>
          </div>

          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Info className="w-4 h-4 text-cyan-600 dark:text-cyan-400" /> Reason / Purpose
            </h3>
            <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>{detail.reason || '—'}</p>
          </div>
        </div>

        {/* Material Items Comparison Table */}
        <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="flex items-center justify-between">
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Package className="w-4 h-4 text-emerald-500" />
              Item Quantities & Inspection Comparison ({detail.items.length})
            </h3>
            {detail.hasVariance ? (
              <span className="inline-flex items-center gap-1.5 text-xs font-bold px-3 py-1 rounded-full bg-amber-500/15 text-amber-600 dark:text-amber-300 border border-amber-500/30">
                <AlertTriangle className="w-3.5 h-3.5" />
                Discrepancy: Δ {detail.totalVarianceQty} units
              </span>
            ) : (
              <span className="inline-flex items-center gap-1.5 text-xs font-semibold px-3 py-1 rounded-full bg-emerald-500/15 text-emerald-600 dark:text-emerald-300 border border-emerald-500/30">
                <CheckCircle2 className="w-3.5 h-3.5" />
                100% Quantity Match
              </span>
            )}
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-xs">
              <thead>
                <tr className="border-b text-left" style={{ borderColor: 'var(--border-base)', color: 'var(--text-muted)' }}>
                  <th className="pb-2.5 pr-4 font-semibold">Material</th>
                  <th className="pb-2.5 pr-4 font-semibold">Code</th>
                  <th className="pb-2.5 pr-4 font-semibold text-right">Requested</th>
                  <th className="pb-2.5 pr-4 font-semibold text-right">Actual (Inspected)</th>
                  <th className="pb-2.5 pr-4 font-semibold text-right">Variance</th>
                  {!isIN && <th className="pb-2.5 pr-4 font-semibold text-right">Stock</th>}
                  <th className="pb-2.5 font-semibold">Notes</th>
                </tr>
              </thead>
              <tbody className="divide-y" style={{ borderColor: 'var(--border-base)' }}>
                {detail.items.map((item) => {
                  const varQty = item.varianceQuantity ?? 0;
                  const hasItemVar = item.actualQuantity !== undefined && item.actualQuantity !== item.requestedQuantity;
                  return (
                    <tr key={item.id} style={{ background: hasItemVar ? 'rgba(245, 158, 11, 0.08)' : undefined }}>
                      <td className="py-3 pr-4 font-medium" style={{ color: 'var(--text-primary)' }}>{item.materialName}</td>
                      <td className="py-3 pr-4 font-mono" style={{ color: 'var(--text-muted)' }}>{item.materialCode}</td>
                      <td className="py-3 pr-4 text-right font-semibold" style={{ color: 'var(--text-secondary)' }}>
                        {item.requestedQuantity} <span style={{ color: 'var(--text-muted)' }} className="text-[10px]">{item.unitAbbreviation}</span>
                      </td>
                      <td className="py-3 pr-4 text-right font-bold" style={{ color: 'var(--text-primary)' }}>
                        {item.actualQuantity ?? '—'} <span style={{ color: 'var(--text-muted)' }} className="text-[10px]">{item.unitAbbreviation}</span>
                      </td>
                      <td className="py-3 pr-4 text-right font-mono font-semibold">
                        {item.actualQuantity !== undefined ? (
                          hasItemVar ? (
                            <span className="text-amber-500">
                              {varQty > 0 ? `+${varQty}` : varQty} ({item.variancePercent}%)
                            </span>
                          ) : (
                            <span className="text-emerald-500">0.00</span>
                          )
                        ) : '—'}
                      </td>
                      {!isIN && (
                        <td className="py-3 pr-4 text-right font-semibold">
                          <span style={{ color: item.stockWarning ? '#f59e0b' : 'var(--text-secondary)' }}>
                            {item.availableStock ?? '—'}
                          </span>
                        </td>
                      )}
                      <td className="py-3 italic" style={{ color: 'var(--text-muted)' }}>{item.remarks || '—'}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>

        {/* Manager Decision Input Section */}
        {isPendingApproval ? (
          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <ShieldCheck className="w-4 h-4 text-emerald-500" />
              Manager Authorization Remarks
            </h3>
            <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>
              Provide optional remarks for authorization (recommended if approving with quantity variance). Remarks are <span className="text-rose-500 font-semibold">mandatory</span> if rejecting this request (minimum 5 characters).
            </p>
            <textarea
              rows={3}
              value={remarks}
              onChange={(e) => { setRemarks(e.target.value); setActionError(''); }}
              placeholder="Authorization remarks or rejection reason…"
              maxLength={1000}
              className="w-full px-4 py-3 rounded-xl text-sm focus:outline-none focus:border-emerald-500 resize-none min-h-[48px]"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>
        ) : (
          <div className="p-4 rounded-xl text-xs" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
            This request is currently in <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{detail.status}</span> and cannot be modified.
          </div>
        )}

        {/* Status Timeline */}
        <div className="p-5 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <h3 className="text-sm font-bold mb-4" style={{ color: 'var(--text-primary)' }}>Status Timeline</h3>
          <StatusTimeline history={detail.statusHistory} />
        </div>

        {/* Sticky Action Footer Bar */}
        {isPendingApproval && (
          <div className="fixed bottom-0 left-0 right-0 z-40 backdrop-blur-md border-t px-4 py-3 shadow-2xl" style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-base)' }}>
            <div className="max-w-4xl mx-auto flex items-center justify-between gap-4">
              <div className="hidden sm:flex items-center gap-2 text-xs font-mono" style={{ color: 'var(--text-muted)' }}>
                <span>{detail.requestNo}</span>
                <span>·</span>
                <span>{detail.items.length} items</span>
                {detail.hasVariance && (
                  <span className="text-amber-500 font-bold">· Has Variance</span>
                )}
              </div>

              <div className="flex items-center gap-3 w-full sm:w-auto justify-end">
                <button
                  type="button"
                  onClick={() => handleOpenModal('REJECTED')}
                  disabled={submitting}
                  className="flex-1 sm:flex-initial flex items-center justify-center gap-2 px-5 py-3 rounded-xl bg-rose-500/10 hover:bg-rose-500/20 text-rose-600 dark:text-rose-400 border border-rose-500/30 text-xs font-bold transition-colors min-h-[48px]"
                >
                  <XCircle className="w-4 h-4" /> Reject Request
                </button>

                <button
                  type="button"
                  onClick={() => handleOpenModal('APPROVED')}
                  disabled={submitting}
                  className="flex-1 sm:flex-initial flex items-center justify-center gap-2 px-6 py-3 rounded-xl bg-emerald-600 hover:bg-emerald-500 text-white text-xs font-extrabold shadow-lg shadow-emerald-600/20 transition-all min-h-[48px]"
                >
                  <ShieldCheck className="w-4 h-4" /> Authorize & Advance
                </button>
              </div>
            </div>
          </div>
        )}
      </div>

      {/* Confirmation Dialog */}
      {modalAction && (
        <ConfirmModal
          isOpen={true}
          action={modalAction}
          requestNo={detail.requestNo}
          hasVariance={detail.hasVariance}
          totalVarianceQty={detail.totalVarianceQty}
          remarks={remarks}
          onConfirm={handleExecuteDecision}
          onCancel={() => setModalAction(null)}
          submitting={submitting}
        />
      )}
    </AppShell>
  );
}
