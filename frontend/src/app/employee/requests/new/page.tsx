'use client';

import React, { useEffect, useState, useCallback, Suspense } from 'react';
import { useRouter, useSearchParams } from 'next/navigation';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { requestsApi } from '@/lib/requestsApi';
import { masterDataApi } from '@/lib/masterDataApi';
import { CreateRequestPayload, RequestItemInput } from '@/types/requests';
import { AlertTriangle, Plus, Trash2, Save, Send, ArrowLeft, Loader2, AlertCircle, Info } from 'lucide-react';

interface MaterialOption { id: string; code: string; name: string; unitAbbr: string; unitId: string; stock?: number; }
interface LookupOption { id: string; name: string; }

function NewRequestPageInner() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const type = (searchParams.get('type') || 'IN').toUpperCase() as 'IN' | 'OUT';

  // Lookup data
  const [materials, setMaterials] = useState<MaterialOption[]>([]);
  const [suppliers, setSuppliers] = useState<LookupOption[]>([]);
  const [vehicles, setVehicles] = useState<LookupOption[]>([]);
  const [drivers, setDrivers] = useState<LookupOption[]>([]);
  const [lookupLoading, setLookupLoading] = useState(true);

  // Form state
  const [supplierId, setSupplierId] = useState('');
  const [destination, setDestination] = useState('');
  const [vehicleId, setVehicleId] = useState('');
  const [driverId, setDriverId] = useState('');
  const [reason, setReason] = useState('');
  const [items, setItems] = useState<{ materialId: string; qty: string; remarks: string }[]>([
    { materialId: '', qty: '', remarks: '' },
  ]);

  // UI state
  const [saving, setSaving] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [serverError, setServerError] = useState('');
  const [confirmSubmit, setConfirmSubmit] = useState(false);

  // Load lookup data
  useEffect(() => {
    const load = async () => {
      try {
        setLookupLoading(true);
        const [mats, sups, vehs, drvs] = await Promise.all([
          masterDataApi.materials.getAll({ isActive: true, pageSize: 500 }),
          masterDataApi.suppliers.getAll({ isActive: true, pageSize: 500 }),
          masterDataApi.vehicles.getAll({ isActive: true, pageSize: 500 }),
          masterDataApi.drivers.getAll({ isActive: true, pageSize: 500 }),
        ]);
        setMaterials(
          mats.items.map((m: any) => ({
            id: m.id, code: m.materialCode, name: m.name,
            unitAbbr: m.unitAbbreviation ?? m.unit?.abbreviation ?? '',
            unitId: m.unitId,
            stock: m.currentStock,
          }))
        );
        setSuppliers(sups.items.map((s: any) => ({ id: s.id, name: s.name })));
        setVehicles(vehs.items.map((v: any) => ({ id: v.id, name: v.vehicleNumber })));
        setDrivers(drvs.items.map((d: any) => ({ id: d.id, name: d.name })));
      } catch {
        setServerError('Failed to load form data. Make sure the backend is running.');
      } finally {
        setLookupLoading(false);
      }
    };
    load();
  }, []);

  const addItem = () => setItems([...items, { materialId: '', qty: '', remarks: '' }]);
  const removeItem = (i: number) => setItems(items.filter((_, idx) => idx !== i));
  const updateItem = (i: number, key: string, val: string) =>
    setItems(items.map((it, idx) => (idx === i ? { ...it, [key]: val } : it)));

  const getMaterial = (id: string) => materials.find((m) => m.id === id);

  const buildPayload = (): CreateRequestPayload => ({
    requestType: type,
    supplierId: type === 'IN' && supplierId ? supplierId : undefined,
    destination: type === 'OUT' && destination ? destination : undefined,
    vehicleId: vehicleId || undefined,
    driverId: driverId || undefined,
    reason: reason || undefined,
    items: items
      .filter((it) => it.materialId)
      .map((it) => ({
        materialId: it.materialId,
        requestedQuantity: parseFloat(it.qty) || 0,
        remarks: it.remarks || undefined,
      })),
  });

  const handleSaveDraft = async () => {
    setServerError('');
    setSaving(true);
    try {
      const req = await requestsApi.create(buildPayload());
      router.push(`/employee/requests/${req.id}`);
    } catch (e: any) {
      setServerError(e.response?.data?.message || e.message || 'Failed to save draft.');
    } finally {
      setSaving(false);
    }
  };

  const handleSubmit = async () => {
    setServerError('');
    setSubmitting(true);
    setConfirmSubmit(false);
    try {
      const req = await requestsApi.create(buildPayload());
      await requestsApi.submit(req.id);
      router.push(`/employee/requests/${req.id}`);
    } catch (e: any) {
      setServerError(e.response?.data?.message || e.message || 'Submission failed.');
    } finally {
      setSubmitting(false);
    }
  };

  const isIN = type === 'IN';
  const busy = saving || submitting;

  return (
    <AppShell
      allowedRoles={['EMPLOYEE', 'ADMIN']}
      pageTitle={`New ${isIN ? 'Material IN' : 'Material OUT'} Request`}
      pageSubtitle={isIN ? 'Log incoming deliveries or supplier consignments' : 'Request materials for production dispatch'}
    >
      <div className="max-w-3xl mx-auto space-y-6">
        {/* Back */}
        <Link href="/employee/requests" className="inline-flex items-center gap-1.5 text-xs transition-colors hover:opacity-80" style={{ color: 'var(--text-muted)' }}>
          <ArrowLeft className="w-3.5 h-3.5" /> Back to My Requests
        </Link>

        {/* Header card */}
        <div className={`p-5 rounded-2xl border ${isIN ? 'bg-cyan-500/10 border-cyan-500/20' : 'bg-orange-500/10 border-orange-500/20'}`}>
          <div className={`inline-flex items-center gap-1.5 text-xs font-bold px-2.5 py-1 rounded-full uppercase ${isIN ? 'bg-cyan-500/20 text-cyan-600 dark:text-cyan-300 border border-cyan-500/30' : 'bg-orange-500/20 text-orange-600 dark:text-orange-300 border border-orange-500/30'}`}>
            {isIN ? '↓ Material IN Request' : '↑ Material OUT Request'}
          </div>
          <p className="mt-2 text-xs" style={{ color: 'var(--text-secondary)' }}>Fill in header details and add at least one material item before submitting.</p>
        </div>

        {serverError && (
          <div className="p-4 rounded-xl bg-rose-500/10 border border-rose-500/20 text-xs text-rose-600 dark:text-rose-300 flex items-start gap-2">
            <AlertCircle className="w-4 h-4 flex-shrink-0 mt-0.5" />
            {serverError}
          </div>
        )}

        {lookupLoading ? (
          <div className="flex items-center gap-3 text-sm py-12 justify-center" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" />
            Loading form data...
          </div>
        ) : (
          <>
            {/* Header Fields */}
            <section className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <h3 className="text-sm font-bold" style={{ color: 'var(--text-primary)' }}>Request Details</h3>

              {isIN ? (
                <div>
                  <label className="block text-xs font-semibold mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                    Supplier <span className="text-rose-500">*</span>
                  </label>
                  <select
                    value={supplierId}
                    onChange={(e) => setSupplierId(e.target.value)}
                    className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-cyan-500 outline-none transition-colors"
                    style={{
                      background: 'var(--input-bg)',
                      border: '1px solid var(--input-border)',
                      color: 'var(--input-text)',
                    }}
                  >
                    <option value="">Select supplier…</option>
                    {suppliers.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
                  </select>
                </div>
              ) : (
                <div>
                  <label className="block text-xs font-semibold mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                    Destination <span className="text-rose-500">*</span>
                  </label>
                  <input
                    value={destination}
                    onChange={(e) => setDestination(e.target.value)}
                    placeholder="e.g. Production Line A, Warehouse B…"
                    className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-orange-500 outline-none transition-colors"
                    style={{
                      background: 'var(--input-bg)',
                      border: '1px solid var(--input-border)',
                      color: 'var(--input-text)',
                    }}
                  />
                </div>
              )}

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div>
                  <label className="block text-xs font-semibold mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                    Vehicle <span className="text-rose-500">*</span>
                  </label>
                  <select
                    value={vehicleId}
                    onChange={(e) => setVehicleId(e.target.value)}
                    className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-cyan-500 outline-none transition-colors"
                    style={{
                      background: 'var(--input-bg)',
                      border: '1px solid var(--input-border)',
                      color: 'var(--input-text)',
                    }}
                  >
                    <option value="">Select vehicle…</option>
                    {vehicles.map((v) => <option key={v.id} value={v.id}>{v.name}</option>)}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-semibold mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                    Driver <span className="text-rose-500">*</span>
                  </label>
                  <select
                    value={driverId}
                    onChange={(e) => setDriverId(e.target.value)}
                    className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-cyan-500 outline-none transition-colors"
                    style={{
                      background: 'var(--input-bg)',
                      border: '1px solid var(--input-border)',
                      color: 'var(--input-text)',
                    }}
                  >
                    <option value="">Select driver…</option>
                    {drivers.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
                  </select>
                </div>
              </div>

              <div>
                <label className="block text-xs font-semibold mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                  Reason / Notes <span className="text-rose-500">*</span>
                </label>
                <textarea
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  placeholder="Briefly describe the purpose of this request…"
                  rows={3}
                  maxLength={500}
                  className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-cyan-500 outline-none transition-colors resize-none"
                  style={{
                    background: 'var(--input-bg)',
                    border: '1px solid var(--input-border)',
                    color: 'var(--input-text)',
                  }}
                />
                <div className="text-right text-[10px] mt-0.5" style={{ color: 'var(--text-muted)' }}>{reason.length}/500</div>
              </div>
            </section>

            {/* Items */}
            <section className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="flex items-center justify-between">
                <h3 className="text-sm font-bold" style={{ color: 'var(--text-primary)' }}>Material Items</h3>
                <button
                  onClick={addItem}
                  disabled={items.length >= 50}
                  className="flex items-center gap-1.5 text-xs font-semibold text-cyan-600 dark:text-cyan-400 hover:opacity-80 disabled:opacity-40 disabled:cursor-not-allowed transition-colors"
                >
                  <Plus className="w-3.5 h-3.5" /> Add Item
                </button>
              </div>

              {items.map((item, idx) => {
                const mat = getMaterial(item.materialId);
                const stockWarn = !isIN && mat && mat.stock !== undefined && parseFloat(item.qty) > mat.stock;
                return (
                  <div
                    key={idx}
                    className="p-4 rounded-xl space-y-3"
                    style={{
                      background: stockWarn ? 'rgba(245, 158, 11, 0.08)' : 'var(--bg-elevated)',
                      border: stockWarn ? '1px solid rgba(245, 158, 11, 0.3)' : '1px solid var(--border-base)',
                    }}
                  >
                    <div className="flex items-center justify-between">
                      <span className="text-xs font-semibold" style={{ color: 'var(--text-muted)' }}>Item #{idx + 1}</span>
                      {items.length > 1 && (
                        <button onClick={() => removeItem(idx)} className="text-rose-500 hover:text-rose-400 p-1 rounded transition-colors">
                          <Trash2 className="w-3.5 h-3.5" />
                        </button>
                      )}
                    </div>

                    <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                      <div className="sm:col-span-2">
                        <label className="block text-[11px] mb-1" style={{ color: 'var(--text-muted)' }}>Material *</label>
                        <select
                          value={item.materialId}
                          onChange={(e) => updateItem(idx, 'materialId', e.target.value)}
                          className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-cyan-500 outline-none"
                          style={{
                            background: 'var(--input-bg)',
                            border: '1px solid var(--input-border)',
                            color: 'var(--input-text)',
                          }}
                        >
                          <option value="">Select material…</option>
                          {materials.map((m) => (
                            <option key={m.id} value={m.id}>{m.code} — {m.name}</option>
                          ))}
                        </select>
                      </div>
                      <div>
                        <label className="block text-[11px] mb-1" style={{ color: 'var(--text-muted)' }}>
                          Quantity * {mat ? <span style={{ color: 'var(--text-muted)' }}>({mat.unitAbbr})</span> : ''}
                        </label>
                        <input
                          type="number"
                          step="0.001"
                          min="0.001"
                          value={item.qty}
                          onChange={(e) => updateItem(idx, 'qty', e.target.value)}
                          placeholder="0.000"
                          className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-cyan-500 outline-none"
                          style={{
                            background: 'var(--input-bg)',
                            border: '1px solid var(--input-border)',
                            color: 'var(--input-text)',
                          }}
                        />
                      </div>
                    </div>

                    {/* OUT stock warning */}
                    {!isIN && mat && mat.stock !== undefined && (
                      <div className="flex items-center gap-1.5 text-[11px]" style={{ color: stockWarn ? '#f59e0b' : 'var(--text-muted)' }}>
                        {stockWarn ? <AlertTriangle className="w-3.5 h-3.5" /> : <Info className="w-3.5 h-3.5" />}
                        Available stock: <span className="font-semibold">{mat.stock} {mat.unitAbbr}</span>
                        {stockWarn && ' — requested quantity exceeds available stock (warning only)'}
                      </div>
                    )}

                    <div>
                      <label className="block text-[11px] mb-1" style={{ color: 'var(--text-muted)' }}>Remarks (optional)</label>
                      <input
                        value={item.remarks}
                        onChange={(e) => updateItem(idx, 'remarks', e.target.value)}
                        placeholder="Optional note for this item…"
                        className="w-full px-3 py-2.5 rounded-xl text-sm focus:border-cyan-500 outline-none"
                        style={{
                          background: 'var(--input-bg)',
                          border: '1px solid var(--input-border)',
                          color: 'var(--input-text)',
                        }}
                      />
                    </div>
                  </div>
                );
              })}
            </section>

            {/* Actions */}
            <div className="flex flex-col sm:flex-row items-center gap-3 justify-end pb-8">
              <Link
                href="/employee/requests"
                className="w-full sm:w-auto px-5 py-2.5 rounded-xl text-sm transition-colors text-center"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-secondary)',
                }}
              >
                Cancel
              </Link>
              <button
                onClick={handleSaveDraft}
                disabled={busy}
                className="w-full sm:w-auto flex items-center justify-center gap-2 px-5 py-2.5 rounded-xl text-sm font-semibold transition-colors disabled:opacity-50"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              >
                {saving ? <Loader2 className="w-4 h-4 animate-spin" /> : <Save className="w-4 h-4" />}
                Save Draft
              </button>
              <button
                onClick={() => setConfirmSubmit(true)}
                disabled={busy}
                className={`w-full sm:w-auto flex items-center justify-center gap-2 px-6 py-2.5 rounded-xl text-sm font-semibold transition-colors disabled:opacity-50 ${isIN ? 'bg-cyan-600 hover:bg-cyan-500 text-white' : 'bg-orange-600 hover:bg-orange-500 text-white'}`}
              >
                {submitting ? <Loader2 className="w-4 h-4 animate-spin" /> : <Send className="w-4 h-4" />}
                Submit Request
              </button>
            </div>
          </>
        )}

        {/* Confirm submit dialog */}
        {confirmSubmit && (
          <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 backdrop-blur-sm p-4">
            <div className="w-full max-w-md rounded-2xl p-6 space-y-4 shadow-xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <h3 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>Confirm Submission</h3>
              <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>
                Once submitted, this request will move to <span className="font-semibold text-amber-500">PENDING_CHECK</span> and cannot be edited. Continue?
              </p>
              <div className="flex gap-3 justify-end">
                <button
                  onClick={() => setConfirmSubmit(false)}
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
                  onClick={handleSubmit}
                  className="px-5 py-2 rounded-xl bg-cyan-600 hover:bg-cyan-500 text-sm font-bold text-white transition-colors"
                >
                  Yes, Submit
                </button>
              </div>
            </div>
          </div>
        )}
      </div>
    </AppShell>
  );
}

export default function NewRequestPage() {
  return (
    <Suspense fallback={<div className="flex items-center justify-center min-h-screen" style={{ background: 'var(--bg-base)', color: 'var(--text-muted)' }}><div>Loading...</div></div>}>
      <NewRequestPageInner />
    </Suspense>
  );
}
