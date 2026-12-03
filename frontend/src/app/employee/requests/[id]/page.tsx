'use client';

import React, { useEffect, useState } from 'react';
import { useParams, useRouter } from 'next/navigation';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { requestsApi } from '@/lib/requestsApi';
import { gateApi } from '@/lib/gateApi';
import { MaterialRequest } from '@/types/requests';
import { RequestStatusBadge, RequestTypeBadge } from '@/components/common/RequestBadges';
import { StatusTimeline } from '@/components/requests/StatusTimeline';
import {
  ArrowLeft, Loader2, AlertCircle, Pencil, XCircle, CheckCircle2,
  Package, Truck, User, Building2, Info, AlertTriangle, QrCode,
  ShieldCheck, ClipboardCheck, Printer, Download, DoorClosed,
} from 'lucide-react';

const fmt = (d?: string | null) =>
  d ? new Date(d).toLocaleString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

const Field = ({ label, value }: { label: string; value?: string | null }) => (
  <div>
    <dt className="text-[11px] font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>{label}</dt>
    <dd className="mt-0.5 text-sm font-medium" style={{ color: 'var(--text-primary)' }}>{value || '—'}</dd>
  </div>
);

export default function RequestDetailPage() {
  const { id } = useParams<{ id: string }>();
  const router = useRouter();
  const [request, setRequest] = useState<MaterialRequest | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [cancelling, setCancelling] = useState(false);
  const [cancelReason, setCancelReason] = useState('');
  const [showCancelModal, setShowCancelModal] = useState(false);
  const [cancelError, setCancelError] = useState('');

  // QR Modal State
  const [showQrModal, setShowQrModal] = useState(false);
  const [qrImageUrl, setQrImageUrl] = useState<string | null>(null);
  const [loadingQr, setLoadingQr] = useState(false);
  const [qrError, setQrError] = useState('');

  const handleOpenQr = async () => {
    setShowQrModal(true);
    if (!qrImageUrl) {
      try {
        setLoadingQr(true);
        setQrError('');
        const url = await gateApi.getQrBlobUrl(id);
        setQrImageUrl(url);
      } catch (err: any) {
        setQrError('Failed to generate or load QR code pass.');
      } finally {
        setLoadingQr(false);
      }
    }
  };

  useEffect(() => {
    const fetch = async () => {
      try {
        setLoading(true);
        const data = await requestsApi.getById(id);
        setRequest(data);
      } catch (e: any) {
        setError(e.response?.data?.message || 'Request not found.');
      } finally {
        setLoading(false);
      }
    };
    fetch();
  }, [id]);

  const handleCancel = async () => {
    if (!cancelReason.trim()) { setCancelError('Reason is required.'); return; }
    try {
      setCancelling(true);
      const updated = await requestsApi.cancel(id, cancelReason);
      setRequest(updated);
      setShowCancelModal(false);
    } catch (e: any) {
      setCancelError(e.response?.data?.message || 'Cancel failed.');
    } finally {
      setCancelling(false);
    }
  };

  const canCancel = request && ['DRAFT', 'PENDING_CHECK'].includes(request.status);
  const canEdit   = request?.status === 'DRAFT';

  if (loading) return (
    <AppShell allowedRoles={['EMPLOYEE', 'ADMIN', 'MANAGER']} pageTitle="Request Detail">
      <div className="flex items-center justify-center py-20 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
        <Loader2 className="w-5 h-5 animate-spin" /> Loading…
      </div>
    </AppShell>
  );

  if (error || !request) return (
    <AppShell allowedRoles={['EMPLOYEE', 'ADMIN', 'MANAGER']} pageTitle="Request Detail">
      <div className="p-5 rounded-xl bg-rose-500/10 border border-rose-500/20 text-rose-600 dark:text-rose-300 flex items-start gap-2 text-sm">
        <AlertCircle className="w-5 h-5 flex-shrink-0 mt-0.5" />
        {error || 'Request not found.'}
      </div>
    </AppShell>
  );

  const isIN = request.requestType === 'IN';

  return (
    <AppShell
      allowedRoles={['EMPLOYEE', 'ADMIN', 'MANAGER']}
      pageTitle={request.requestNo}
      pageSubtitle={`${request.requestType} Request · ${request.status}`}
    >
      <div className="max-w-4xl mx-auto space-y-6">
        {/* Back + Actions */}
        <div className="flex items-center justify-between flex-wrap gap-3">
          <Link href="/employee/requests" className="inline-flex items-center gap-1.5 text-xs transition-colors hover:opacity-80" style={{ color: 'var(--text-muted)' }}>
            <ArrowLeft className="w-3.5 h-3.5" /> Back to My Requests
          </Link>
          <div className="flex gap-2 flex-wrap">
            {request.status !== 'DRAFT' && (
              <button
                onClick={handleOpenQr}
                className="flex items-center gap-1.5 px-3 py-2 rounded-xl border border-purple-500/30 text-xs font-semibold text-purple-600 dark:text-purple-400 hover:bg-purple-500/10 transition-colors"
                style={{ background: 'var(--bg-elevated)' }}
              >
                <QrCode className="w-3.5 h-3.5" /> View QR Pass
              </button>
            )}
            {canEdit && (
              <Link
                href={`/employee/requests/${id}/edit`}
                className="flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-semibold transition-colors"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-secondary)',
                }}
              >
                <Pencil className="w-3.5 h-3.5" /> Edit Draft
              </Link>
            )}
            {canCancel && (
              <button
                onClick={() => setShowCancelModal(true)}
                className="flex items-center gap-1.5 px-3 py-2 rounded-xl border border-rose-500/30 text-xs font-semibold text-rose-600 dark:text-rose-400 hover:bg-rose-500/10 transition-colors"
                style={{ background: 'var(--bg-elevated)' }}
              >
                <XCircle className="w-3.5 h-3.5" /> Cancel Request
              </button>
            )}
          </div>
        </div>

        {/* Main Header card */}
        <div className={`p-6 rounded-3xl border ${isIN ? 'bg-cyan-500/10 border-cyan-500/20' : 'bg-orange-500/10 border-orange-500/20'}`}>
          <div className="flex items-start justify-between flex-wrap gap-3 mb-4">
            <div className="flex items-center gap-3">
              <RequestTypeBadge type={request.requestType} />
              <span className="font-mono text-xl font-black" style={{ color: 'var(--text-primary)' }}>{request.requestNo}</span>
            </div>
            <RequestStatusBadge status={request.status} />
          </div>

          {request.qrValue && (
            <div className="flex items-center gap-2 mb-4 text-xs" style={{ color: 'var(--text-secondary)' }}>
              <QrCode className="w-3.5 h-3.5 text-cyan-600 dark:text-cyan-400" />
              QR Value: <span className="font-mono text-cyan-700 dark:text-cyan-300 font-semibold">{request.qrValue}</span>
              <span style={{ color: 'var(--text-muted)' }}>(Official Gate QR Pass)</span>
            </div>
          )}

          <dl className="grid grid-cols-2 sm:grid-cols-4 gap-4">
            <Field label="Requested By" value={request.requestedByName} />
            <Field label="Requested At" value={fmt(request.requestedAt)} />
            <Field label="Submitted At" value={fmt(request.submittedAt)} />
            <Field label="Completed At" value={fmt(request.completedAt)} />
          </dl>
        </div>

        {/* Details grid */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          {/* Logistics */}
          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Truck className="w-4 h-4 text-cyan-600 dark:text-cyan-400" /> Logistics
            </h3>
            <dl className="space-y-3">
              {isIN ? (
                <Field label="Supplier" value={request.supplierName} />
              ) : (
                <Field label="Destination" value={request.destination} />
              )}
              <Field label="Vehicle" value={request.vehicleNumber} />
              <Field label="Driver" value={request.driverName} />
            </dl>
          </div>

          {/* Reason */}
          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Info className="w-4 h-4 text-cyan-600 dark:text-cyan-400" /> Reason
            </h3>
            <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>{request.reason || '—'}</p>
          </div>
        </div>

        {/* Items table */}
        <div className="p-5 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <h3 className="text-sm font-bold flex items-center gap-2 mb-4" style={{ color: 'var(--text-primary)' }}>
            <Package className="w-4 h-4 text-cyan-600 dark:text-cyan-400" /> Material Items ({request.items.length})
          </h3>
          <div className="overflow-x-auto">
            <table className="w-full text-xs">
              <thead>
                <tr className="border-b text-left" style={{ borderColor: 'var(--border-base)', color: 'var(--text-muted)' }}>
                  <th className="pb-2 font-semibold pr-4">Material</th>
                  <th className="pb-2 font-semibold pr-4">Code</th>
                  <th className="pb-2 font-semibold pr-4 text-right">Requested Qty</th>
                  {request.requestType === 'OUT' && <th className="pb-2 font-semibold pr-4 text-right">In Stock</th>}
                  <th className="pb-2 font-semibold pr-4 text-right">Actual Qty</th>
                  <th className="pb-2 font-semibold">Remarks</th>
                </tr>
              </thead>
              <tbody className="divide-y" style={{ borderColor: 'var(--border-base)' }}>
                {request.items.map((item) => (
                  <tr key={item.id} style={{ background: item.stockWarning ? 'rgba(245, 158, 11, 0.08)' : undefined }}>
                    <td className="py-2.5 pr-4 font-medium" style={{ color: 'var(--text-primary)' }}>{item.materialName}</td>
                    <td className="py-2.5 pr-4 font-mono" style={{ color: 'var(--text-muted)' }}>{item.materialCode}</td>
                    <td className="py-2.5 pr-4 text-right font-semibold" style={{ color: 'var(--text-primary)' }}>
                      {item.requestedQuantity} <span style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                    </td>
                    {request.requestType === 'OUT' && (
                      <td className="py-2.5 pr-4 text-right">
                        <span className="font-semibold" style={{ color: item.stockWarning ? '#f59e0b' : 'var(--text-secondary)' }}>
                          {item.availableStock ?? '—'} {item.unitAbbreviation}
                        </span>
                        {item.stockWarning && <AlertTriangle className="w-3 h-3 text-amber-500 inline ml-1" />}
                      </td>
                    )}
                    <td className="py-2.5 pr-4 text-right" style={{ color: 'var(--text-secondary)' }}>{item.actualQuantity ?? '—'}</td>
                    <td className="py-2.5 italic" style={{ color: 'var(--text-muted)' }}>{item.remarks || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        {/* Status Timeline */}
        <div className="p-5 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <h3 className="text-sm font-bold mb-4" style={{ color: 'var(--text-primary)' }}>Status Timeline</h3>
          <StatusTimeline history={request.statusHistory} />
        </div>

        {/* Inspection, Approval & Gate Panels */}
        {(request.inspection || request.approval || request.gate) && (
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            {request.inspection && (
              <div className="p-5 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                    <ClipboardCheck className="w-4 h-4 text-amber-500" /> Physical Inspection
                  </h3>
                  <span className={`inline-flex items-center gap-1 text-[11px] font-bold px-2 py-0.5 rounded-full border ${
                    request.inspection.result === 'ACCEPTED'
                      ? 'bg-emerald-500/10 text-emerald-600 dark:text-emerald-300 border-emerald-500/20'
                      : 'bg-rose-500/10 text-rose-600 dark:text-rose-300 border-rose-500/20'
                  }`}>
                    {request.inspection.result === 'ACCEPTED' ? (
                      <><CheckCircle2 className="w-3 h-3" /> Accepted</>
                    ) : (
                      <><XCircle className="w-3 h-3" /> Rejected</>
                    )}
                  </span>
                </div>
                <dl className="grid grid-cols-2 gap-3 text-xs">
                  <Field label="Inspector" value={request.inspection.checkedByName} />
                  <Field label="Inspected At" value={fmt(request.inspection.checkedAt)} />
                </dl>
                {request.inspection.remarks && (
                  <div className="pt-2 border-t text-xs" style={{ borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
                    <span className="font-medium" style={{ color: 'var(--text-muted)' }}>Remarks: </span>
                    {request.inspection.remarks}
                  </div>
                )}
              </div>
            )}

            {request.approval && (
              <div className="p-5 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                    <ShieldCheck className="w-4 h-4 text-emerald-500" /> Manager Approval
                  </h3>
                  <span className={`inline-flex items-center gap-1 text-[11px] font-bold px-2 py-0.5 rounded-full border ${
                    request.approval.action === 'APPROVED'
                      ? 'bg-emerald-500/10 text-emerald-600 dark:text-emerald-300 border-emerald-500/20'
                      : 'bg-rose-500/10 text-rose-600 dark:text-rose-300 border-rose-500/20'
                  }`}>
                    {request.approval.action === 'APPROVED' ? (
                      <><CheckCircle2 className="w-3 h-3" /> Approved</>
                    ) : (
                      <><XCircle className="w-3 h-3" /> Rejected</>
                    )}
                  </span>
                </div>
                <dl className="grid grid-cols-2 gap-3 text-xs">
                  <Field label="Approver" value={request.approval.approvedByName} />
                  <Field label="Approved At" value={fmt(request.approval.createdAt)} />
                </dl>
                {request.approval.remarks && (
                  <div className="pt-2 border-t text-xs" style={{ borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
                    <span className="font-medium" style={{ color: 'var(--text-muted)' }}>Remarks: </span>
                    {request.approval.remarks}
                  </div>
                )}
              </div>
            )}

            {/* Gate Confirmation Section */}
            {request.gate && (
              <div className="p-5 rounded-2xl space-y-3 sm:col-span-2" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                    <DoorClosed className="w-4 h-4 text-purple-600 dark:text-purple-400" /> Gate Confirmation Receipt
                  </h3>
                  <span className="inline-flex items-center gap-1 text-[11px] font-bold px-2 py-0.5 rounded-full border bg-emerald-500/10 text-emerald-600 dark:text-emerald-300 border-emerald-500/20">
                    <CheckCircle2 className="w-3 h-3" /> Confirmed at Gate
                  </span>
                </div>
                <dl className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
                  <Field label="Operator" value={request.gate.gateOperatorName} />
                  <Field label="Confirmed At" value={fmt(request.gate.confirmedAt)} />
                  <Field label="Recorded Vehicle" value={request.gate.vehicleNumber} />
                  <Field label="Recorded Driver" value={request.gate.driverName} />
                </dl>
                {request.gate.remarks && (
                  <div className="pt-2 border-t text-xs" style={{ borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
                    <span className="font-medium" style={{ color: 'var(--text-muted)' }}>Gate Remarks: </span>
                    {request.gate.remarks}
                  </div>
                )}
              </div>
            )}
          </div>
        )}
      </div>

      {/* QR Code Pass Modal */}
      {showQrModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 backdrop-blur-sm p-4">
          <div className="w-full max-w-sm rounded-3xl p-6 space-y-5 text-center shadow-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div>
              <span className="text-xs font-bold uppercase tracking-wider text-purple-600 dark:text-purple-400">
                Official Factory Gate Pass
              </span>
              <h3 className="text-lg font-black font-mono mt-1" style={{ color: 'var(--text-primary)' }}>
                {request.requestNo}
              </h3>
              <p className="text-xs mt-1" style={{ color: 'var(--text-secondary)' }}>
                Present this QR code to the gate security operator upon vehicle arrival.
              </p>
            </div>

            <div className="p-4 bg-white rounded-2xl inline-block mx-auto shadow-inner qr-print-area">
              {loadingQr ? (
                <div className="w-48 h-48 flex items-center justify-center text-slate-600">
                  <Loader2 className="w-8 h-8 animate-spin text-purple-600" />
                </div>
              ) : qrError ? (
                <div className="w-48 h-48 flex flex-col items-center justify-center text-rose-500 text-xs p-2">
                  <AlertCircle className="w-6 h-6 mb-1" />
                  <span>{qrError}</span>
                </div>
              ) : qrImageUrl ? (
                /* eslint-disable-next-line @next/next/no-img-element */
                <img src={qrImageUrl} alt={`QR Code for ${request.requestNo}`} className="w-48 h-48 mx-auto" />
              ) : null}
            </div>

            <div className="text-xs space-y-1" style={{ color: 'var(--text-secondary)' }}>
              <div>Type: <strong style={{ color: 'var(--text-primary)' }}>{request.requestType}</strong> · Vehicle: <strong style={{ color: 'var(--text-primary)' }}>{request.vehicleNumber || '—'}</strong></div>
              <div>Driver: <strong style={{ color: 'var(--text-primary)' }}>{request.driverName || '—'}</strong></div>
            </div>

            <div className="flex gap-2">
              <button
                onClick={() => window.print()}
                className="flex-1 py-2.5 rounded-xl text-xs font-semibold transition-colors flex items-center justify-center gap-1.5"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              >
                <Printer className="w-3.5 h-3.5" /> Print Pass
              </button>
              <button
                onClick={() => setShowQrModal(false)}
                className="flex-1 py-2.5 rounded-xl bg-purple-600 hover:bg-purple-500 text-xs font-semibold text-white transition-colors"
              >
                Close
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Cancel Modal */}
      {showCancelModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 backdrop-blur-sm p-4">
          <div className="w-full max-w-md rounded-2xl p-6 space-y-4 shadow-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-base font-bold flex items-center gap-2 text-rose-600 dark:text-rose-400">
              <XCircle className="w-5 h-5" /> Cancel Request
            </h3>
            <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>
              Please provide a reason for cancelling <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{request.requestNo}</span>.
            </p>
            <textarea
              value={cancelReason}
              onChange={(e) => { setCancelReason(e.target.value); setCancelError(''); }}
              placeholder="Reason for cancellation…"
              rows={3}
              maxLength={500}
              className="w-full px-3 py-2.5 rounded-xl text-sm outline-none focus:border-rose-500 resize-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
            {cancelError && <p className="text-xs text-rose-500">{cancelError}</p>}
            <div className="flex gap-3 justify-end">
              <button
                onClick={() => { setShowCancelModal(false); setCancelError(''); }}
                className="px-4 py-2 rounded-xl text-sm transition-colors"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-secondary)',
                }}
              >
                Go Back
              </button>
              <button
                onClick={handleCancel}
                disabled={cancelling}
                className="flex items-center gap-2 px-5 py-2 rounded-xl bg-rose-600 hover:bg-rose-500 text-sm font-bold text-white transition-colors disabled:opacity-50"
              >
                {cancelling ? <Loader2 className="w-4 h-4 animate-spin" /> : <XCircle className="w-4 h-4" />}
                Cancel Request
              </button>
            </div>
          </div>
        </div>
      )}
    </AppShell>
  );
}
