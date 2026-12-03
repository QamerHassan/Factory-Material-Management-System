'use client';

import React, { useEffect, useState } from 'react';
import { useParams } from 'next/navigation';
import Link from 'next/link';
import { requestsApi } from '@/lib/requestsApi';
import { MaterialRequest } from '@/types/requests';
import { RequestStatusBadge, RequestTypeBadge } from '@/components/common/RequestBadges';
import { StatusTimeline } from '@/components/requests/StatusTimeline';
import { AppShell } from '@/components/layout/AppShell';
import {
  ArrowLeft, Loader2, AlertCircle, XCircle, CheckCircle2,
  Package, Truck, Info, QrCode, ClipboardCheck, ShieldCheck,
} from 'lucide-react';

const fmt = (d?: string | null) =>
  d ? new Date(d).toLocaleString('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

const Field = ({ label, value }: { label: string; value?: string | null }) => (
  <div>
    <dt className="text-[11px] font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>{label}</dt>
    <dd className="mt-0.5 text-sm" style={{ color: 'var(--text-primary)' }}>{value || '—'}</dd>
  </div>
);

export default function AdminRequestDetailPage() {
  const { id } = useParams<{ id: string }>();
  const [request, setRequest] = useState<MaterialRequest | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [cancelling, setCancelling] = useState(false);
  const [cancelReason, setCancelReason] = useState('');
  const [showCancelModal, setShowCancelModal] = useState(false);
  const [cancelError, setCancelError] = useState('');

  useEffect(() => {
    requestsApi.getById(id)
      .then(setRequest)
      .catch((e) => setError(e.response?.data?.message || 'Request not found.'))
      .finally(() => setLoading(false));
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

  const isTerminal = request && ['COMPLETED', 'CANCELLED', 'REJECTED_CHECK', 'REJECTED_APPROVAL'].includes(request.status);
  const canCancel = request && !isTerminal;

  if (loading) return (
    <AppShell allowedRoles={['ADMIN']} pageTitle="Request Detail">
      <div className="flex items-center justify-center py-20 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
        <Loader2 className="w-5 h-5 animate-spin" /> Loading…
      </div>
    </AppShell>
  );

  if (error || !request) return (
    <AppShell allowedRoles={['ADMIN']} pageTitle="Request Detail">
      <div
        className="p-5 rounded-xl flex items-start gap-2 text-sm"
        style={{
          background: 'var(--color-danger-subtle)',
          border: '1px solid var(--color-danger-border)',
          color: 'var(--color-danger)',
        }}
      >
        <AlertCircle className="w-5 h-5 flex-shrink-0" /> {error || 'Not found.'}
      </div>
    </AppShell>
  );

  return (
    <AppShell allowedRoles={['ADMIN']} pageTitle={request.requestNo} pageSubtitle="Admin request view and management">
      <div className="max-w-4xl mx-auto space-y-6">
        <div className="flex items-center justify-between flex-wrap gap-3">
          <Link
            href="/admin/requests"
            className="inline-flex items-center gap-1.5 text-xs transition-colors"
            style={{ color: 'var(--text-muted)' }}
          >
            <ArrowLeft className="w-3.5 h-3.5" /> Back to All Requests
          </Link>

          {canCancel && (
            <button
              onClick={() => { setCancelReason(''); setCancelError(''); setShowCancelModal(true); }}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-semibold transition-all"
              style={{
                background: 'var(--color-danger-subtle)',
                color: 'var(--color-danger)',
                border: '1px solid var(--color-danger-border)',
              }}
            >
              <XCircle className="w-3.5 h-3.5" /> Cancel Request
            </button>
          )}
        </div>

        {/* Header Banner */}
        <div className="p-6 rounded-3xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="flex items-start justify-between flex-wrap gap-3 mb-4">
            <div className="flex items-center gap-3">
              <RequestTypeBadge type={request.requestType} />
              <span className="font-mono text-xl font-black" style={{ color: 'var(--text-primary)' }}>{request.requestNo}</span>
            </div>
            <RequestStatusBadge status={request.status} />
          </div>
          <dl className="grid grid-cols-2 sm:grid-cols-4 gap-4">
            <Field label="Requested By" value={request.requestedByName} />
            <Field label="Requested At" value={fmt(request.requestedAt)} />
            <Field label="Submitted At" value={fmt(request.submittedAt)} />
            <Field label="Completed At" value={fmt(request.completedAt)} />
          </dl>
        </div>

        {/* QR value if available */}
        {request.qrValue && (
          <div
            className="p-4 rounded-2xl flex items-center justify-between"
            style={{
              background: 'var(--color-info-subtle)',
              border: '1px solid var(--color-info-border)',
            }}
          >
            <div className="flex items-center gap-3">
              <QrCode className="w-5 h-5" style={{ color: 'var(--color-info)' }} />
              <div>
                <div className="text-xs font-semibold" style={{ color: 'var(--color-info)' }}>QR Code Value</div>
                <div className="font-mono text-xs" style={{ color: 'var(--text-secondary)' }}>{request.qrValue}</div>
              </div>
            </div>
            <span
              className="text-[10px] px-2 py-0.5 rounded-full font-mono"
              style={{
                background: 'var(--color-info-subtle)',
                color: 'var(--color-info)',
                border: '1px solid var(--color-info-border)',
              }}
            >
              Ready for Gate
            </span>
          </div>
        )}

        {/* Details */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Truck className="w-4 h-4" style={{ color: 'var(--color-info)' }} /> Logistics
            </h3>
            <dl className="space-y-3">
              {request.requestType === 'IN'
                ? <Field label="Supplier" value={request.supplierName} />
                : <Field label="Destination" value={request.destination} />}
              <Field label="Vehicle" value={request.vehicleNumber} />
              <Field label="Driver" value={request.driverName} />
            </dl>
          </div>
          <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Info className="w-4 h-4" style={{ color: 'var(--color-info)' }} /> Reason
            </h3>
            <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>{request.reason || '—'}</p>
          </div>
        </div>

        {/* Items */}
        <div className="p-5 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <h3 className="text-sm font-bold flex items-center gap-2 mb-4" style={{ color: 'var(--text-primary)' }}>
            <Package className="w-4 h-4" style={{ color: 'var(--color-info)' }} /> Items ({request.items.length})
          </h3>
          <div className="overflow-x-auto">
            <table className="w-full text-xs">
              <thead>
                <tr style={{ borderBottom: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
                  <th className="pb-2 pr-4 font-semibold text-left">Material</th>
                  <th className="pb-2 pr-4 font-semibold text-left">Code</th>
                  <th className="pb-2 pr-4 font-semibold text-right">Req. Qty</th>
                  <th className="pb-2 font-semibold text-right">Actual Qty</th>
                </tr>
              </thead>
              <tbody>
                {request.items.map((item) => (
                  <tr key={item.id} style={{ borderBottom: '1px solid var(--border-base)' }}>
                    <td className="py-2.5 pr-4 font-medium" style={{ color: 'var(--text-primary)' }}>{item.materialName}</td>
                    <td className="py-2.5 pr-4 font-mono" style={{ color: 'var(--text-muted)' }}>{item.materialCode}</td>
                    <td className="py-2.5 pr-4 text-right" style={{ color: 'var(--text-primary)' }}>
                      {item.requestedQuantity} <span style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                    </td>
                    <td className="py-2.5 text-right" style={{ color: 'var(--text-muted)' }}>{item.actualQuantity ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        {/* Inspection & Approval Panels */}
        {(request.inspection || request.approval) && (
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            {request.inspection && (
              <div className="p-5 rounded-2xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                    <ClipboardCheck className="w-4 h-4" style={{ color: 'var(--color-warning)' }} /> Physical Inspection
                  </h3>
                  <span
                    className="inline-flex items-center gap-1 text-[11px] font-bold px-2 py-0.5 rounded-full border"
                    style={request.inspection.result === 'ACCEPTED'
                      ? { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' }
                      : { background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' }
                    }
                  >
                    {request.inspection.result === 'ACCEPTED' ? <><CheckCircle2 className="w-3 h-3" /> Accepted</> : <><XCircle className="w-3 h-3" /> Rejected</>}
                  </span>
                </div>
                <dl className="grid grid-cols-2 gap-3 text-xs">
                  <Field label="Inspector" value={request.inspection.checkedByName} />
                  <Field label="Inspected At" value={fmt(request.inspection.checkedAt)} />
                </dl>
                {request.inspection.remarks && (
                  <div className="pt-2 text-xs" style={{ borderTop: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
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
                    <ShieldCheck className="w-4 h-4" style={{ color: 'var(--color-success)' }} /> Manager Approval
                  </h3>
                  <span
                    className="inline-flex items-center gap-1 text-[11px] font-bold px-2 py-0.5 rounded-full border"
                    style={request.approval.action === 'APPROVED'
                      ? { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' }
                      : { background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' }
                    }
                  >
                    {request.approval.action === 'APPROVED' ? <><CheckCircle2 className="w-3 h-3" /> Approved</> : <><XCircle className="w-3 h-3" /> Rejected</>}
                  </span>
                </div>
                <dl className="grid grid-cols-2 gap-3 text-xs">
                  <Field label="Approver" value={request.approval.approvedByName} />
                  <Field label="Approved At" value={fmt(request.approval.createdAt)} />
                </dl>
                {request.approval.remarks && (
                  <div className="pt-2 text-xs" style={{ borderTop: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
                    <span className="font-medium" style={{ color: 'var(--text-muted)' }}>Remarks: </span>
                    {request.approval.remarks}
                  </div>
                )}
              </div>
            )}
          </div>
        )}

        {/* Status Timeline */}
        <div className="p-5 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <h3 className="text-sm font-bold mb-4" style={{ color: 'var(--text-primary)' }}>Status Timeline</h3>
          <StatusTimeline history={request.statusHistory} />
        </div>
      </div>

      {/* Cancel Modal */}
      {showCancelModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm">
          <div
            className="w-full max-w-md p-6 rounded-3xl shadow-2xl space-y-4"
            style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
          >
            <h3 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>Cancel Request {request.requestNo}</h3>
            <p className="text-xs" style={{ color: 'var(--text-muted)' }}>
              As an Administrator, you can cancel this request. Please provide a clear reason for the audit trail.
            </p>
            {cancelError && (
              <div
                className="p-3 rounded-xl text-xs"
                style={{
                  background: 'var(--color-danger-subtle)',
                  border: '1px solid var(--color-danger-border)',
                  color: 'var(--color-danger)',
                }}
              >
                {cancelError}
              </div>
            )}
            <textarea
              rows={3}
              value={cancelReason}
              onChange={(e) => setCancelReason(e.target.value)}
              placeholder="Reason for cancellation…"
              className="w-full px-3 py-2 rounded-xl text-sm focus:outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                onClick={() => setShowCancelModal(false)}
                className="px-4 py-2 rounded-xl text-xs font-semibold transition-colors"
                style={{ color: 'var(--text-muted)' }}
              >
                Keep Request
              </button>
              <button
                type="button"
                disabled={cancelling}
                onClick={handleCancel}
                className="px-4 py-2 rounded-xl text-xs font-semibold transition-all disabled:opacity-50 flex items-center gap-1.5"
                style={{ background: 'var(--color-danger)', color: '#ffffff' }}
              >
                {cancelling ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <XCircle className="w-3.5 h-3.5" />}
                Confirm Cancellation
              </button>
            </div>
          </div>
        </div>
      )}
    </AppShell>
  );
}
