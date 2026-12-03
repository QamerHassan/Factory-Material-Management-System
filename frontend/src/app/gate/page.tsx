'use client';

import React, { useState, useEffect, useRef, useCallback, Suspense } from 'react';
import { useSearchParams, useRouter } from 'next/navigation';
import { AppShell } from '@/components/layout/AppShell';
import { useAuth } from '@/contexts/AuthContext';
import { ChartCard } from '@/components/charts/ChartCard';
import { DonutChartViz, BarChartViz } from '@/components/charts/ChartPrimitives';
import { gateApi } from '@/lib/gateApi';
import {
  GateSummary,
  GateReadyItem,
  GateLookupResponse,
  ConfirmGateResult,
  GateHistoryItem,
} from '@/types/gate';
import {
  QrCode,
  Search,
  CheckCircle2,
  AlertTriangle,
  XCircle,
  Truck,
  UserCheck,
  Building2,
  Clock,
  ArrowDownToLine,
  ArrowUpFromLine,
  Boxes,
  RefreshCw,
  Camera,
  CameraOff,
  ShieldAlert,
  FileText,
  Printer,
  ChevronRight,
  Filter,
  Check,
  AlertCircle,
  Layers,
  History as HistoryIcon,
  Eye,
} from 'lucide-react';

function GateDashboardContent() {
  const { user } = useAuth();
  const searchParams = useSearchParams();
  const router = useRouter();

  // Active Tab: 'queue' | 'verify' | 'history'
  const initialTab = searchParams.get('tab') === 'history' ? 'history' : searchParams.get('tab') === 'queue' ? 'queue' : 'verify';
  const [activeTab, setActiveTab] = useState<'queue' | 'verify' | 'history'>(initialTab);

  // ── Summary KPI State ──────────────────────────────────────────────────────
  const [summary, setSummary] = useState<GateSummary | null>(null);
  const [loadingSummary, setLoadingSummary] = useState(false);

  // ── Queue State ────────────────────────────────────────────────────────────
  const [readyQueue, setReadyQueue] = useState<GateReadyItem[]>([]);
  const [queueTotal, setQueueTotal] = useState(0);
  const [queuePage, setQueuePage] = useState(1);
  const [queueTypeFilter, setQueueTypeFilter] = useState<string>('');
  const [queueSearch, setQueueSearch] = useState<string>('');
  const [loadingQueue, setLoadingQueue] = useState(false);

  // ── Verification / Lookup State ───────────────────────────────────────────
  const [lookupQuery, setLookupQuery] = useState<string>(searchParams.get('req') || '');
  const [lookupResult, setLookupResult] = useState<GateLookupResponse | null>(null);
  const [loadingLookup, setLoadingLookup] = useState(false);
  const [lookupError, setLookupError] = useState<string | null>(null);

  // Confirmation Form State
  const [scanMethod, setScanMethod] = useState<'QR' | 'MANUAL'>('MANUAL');
  const [confirmedQuantities, setConfirmedQuantities] = useState<Record<string, number>>({});
  const [overrideVehicle, setOverrideVehicle] = useState<string>('');
  const [overrideDriver, setOverrideDriver] = useState<string>('');
  const [confirmationRemarks, setConfirmationRemarks] = useState<string>('');
  const [submittingConfirmation, setSubmittingConfirmation] = useState(false);
  const [confirmationError, setConfirmationError] = useState<string | null>(null);
  const [confirmationResult, setConfirmationResult] = useState<ConfirmGateResult | null>(null);

  // ── Scanner State ─────────────────────────────────────────────────────────
  const [scannerActive, setScannerActive] = useState(false);
  const [scannerError, setScannerError] = useState<string | null>(null);
  const scannerRef = useRef<unknown>(null);

  // ── History State ──────────────────────────────────────────────────────────
  const [historyItems, setHistoryItems] = useState<GateHistoryItem[]>([]);
  const [historyTotal, setHistoryTotal] = useState(0);
  const [historyPage, setHistoryPage] = useState(1);
  const [historyTypeFilter, setHistoryTypeFilter] = useState<string>('');
  const [loadingHistory, setLoadingHistory] = useState(false);

  // Fetch Summary
  const fetchSummary = useCallback(async () => {
    try {
      setLoadingSummary(true);
      const data = await gateApi.getSummary();
      setSummary(data);
    } catch (err: unknown) {
      console.error('Failed to load gate summary', err);
    } finally {
      setLoadingSummary(false);
    }
  }, []);

  // Fetch Queue
  const fetchQueue = useCallback(async () => {
    try {
      setLoadingQueue(true);
      const data = await gateApi.getReadyQueue({
        requestType: queueTypeFilter || undefined,
        search: queueSearch || undefined,
        page: queuePage,
        pageSize: 15,
      });
      setReadyQueue(data.items);
      setQueueTotal(data.totalCount);
    } catch (err: unknown) {
      console.error('Failed to load ready queue', err);
    } finally {
      setLoadingQueue(false);
    }
  }, [queueTypeFilter, queueSearch, queuePage]);

  // Fetch History
  const fetchHistory = useCallback(async () => {
    try {
      setLoadingHistory(true);
      const data = await gateApi.getHistory({
        requestType: historyTypeFilter || undefined,
        page: historyPage,
        pageSize: 15,
      });
      setHistoryItems(data.items);
      setHistoryTotal(data.totalCount);
    } catch (err: unknown) {
      console.error('Failed to load gate history', err);
    } finally {
      setLoadingHistory(false);
    }
  }, [historyTypeFilter, historyPage]);

  // Initial load
  useEffect(() => {
    fetchSummary();
  }, [fetchSummary]);

  useEffect(() => {
    if (activeTab === 'queue') {
      fetchQueue();
    } else if (activeTab === 'history') {
      fetchHistory();
    }
  }, [activeTab, fetchQueue, fetchHistory]);

  // Perform Lookup
  const handlePerformLookup = async (reqNoToSearch?: string, method: 'QR' | 'MANUAL' = 'MANUAL') => {
    const term = (reqNoToSearch || lookupQuery).trim();
    if (!term) return;

    try {
      setLoadingLookup(true);
      setLookupError(null);
      setConfirmationError(null);
      setConfirmationResult(null);

      const res = await gateApi.lookupByRequestNo(term);
      setLookupResult(res);
      setScanMethod(method);

      // Pre-fill fields
      setOverrideVehicle(res.vehicleNumber || '');
      setOverrideDriver(res.driverName || '');
      setConfirmationRemarks('');

      // Pre-fill confirmed quantities with approved quantities
      const initialQtyMap: Record<string, number> = {};
      if (res.items) {
        res.items.forEach((item) => {
          initialQtyMap[item.requestItemId] = item.approvedQuantity;
        });
      }
      setConfirmedQuantities(initialQtyMap);

      if (activeTab !== 'verify') {
        setActiveTab('verify');
      }
    } catch (err: unknown) {
      setLookupResult(null);
      const errRes = (err as { response?: { data?: { error?: { message?: string } } } })?.response?.data?.error?.message;
      setLookupError(errRes || `Request '${term}' could not be found.`);
    } finally {
      setLoadingLookup(false);
    }
  };

  // If URL has `req` query param, automatically trigger lookup
  useEffect(() => {
    const queryReq = searchParams.get('req');
    if (queryReq) {
      setLookupQuery(queryReq);
      handlePerformLookup(queryReq);
    }
  }, [searchParams]);

  // Setup HTML5 QR Scanner
  useEffect(() => {
    let html5QrCode: any = null;

    if (scannerActive && activeTab === 'verify') {
      import('html5-qrcode')
        .then(({ Html5Qrcode }) => {
          html5QrCode = new Html5Qrcode('qr-reader-container');
          scannerRef.current = html5QrCode;

          html5QrCode
            .start(
              { facingMode: 'environment' },
              {
                fps: 10,
                qrbox: { width: 250, height: 250 },
              },
              (decodedText: string) => {
                // Scanned!
                setScannerActive(false);
                html5QrCode.stop().catch(() => {});
                setLookupQuery(decodedText);
                handlePerformLookup(decodedText, 'QR');
              },
              () => {
                // Scanning frame (ignore frame misses)
              }
            )
            .catch((err: any) => {
              setScannerError(`Camera error: ${err?.message || 'Could not access camera'}`);
              setScannerActive(false);
            });
        })
        .catch(() => {
          setScannerError('Could not initialize scanner library');
          setScannerActive(false);
        });
    }

    return () => {
      if (html5QrCode && html5QrCode.isScanning) {
        html5QrCode.stop().catch(() => {});
      }
    };
  }, [scannerActive, activeTab]);

  // Validation Calculations
  const isVehicleMismatch =
    Boolean(lookupResult?.vehicleNumber) &&
    overrideVehicle.trim().toLowerCase() !== (lookupResult?.vehicleNumber || '').trim().toLowerCase();

  const isDriverMismatch =
    Boolean(lookupResult?.driverName) &&
    overrideDriver.trim().toLowerCase() !== (lookupResult?.driverName || '').trim().toLowerCase();

  const isQuantityReduced = lookupResult?.items?.some((i) => {
    const confirmed = confirmedQuantities[i.requestItemId] ?? i.approvedQuantity;
    return confirmed < i.approvedQuantity;
  });

  const remarksRequired = isVehicleMismatch || isDriverMismatch || isQuantityReduced;

  const hasInsufficientStock = lookupResult?.type === 'OUT' && lookupResult?.items?.some((i) => {
    const confirmed = confirmedQuantities[i.requestItemId] ?? i.approvedQuantity;
    return (i.availableStock ?? 0) < confirmed;
  });

  const hasZeroTotalQuantity = !Object.values(confirmedQuantities).some((qty) => qty > 0);

  const canConfirm =
    lookupResult &&
    (lookupResult.allowedAction === 'CONFIRM_IN' || lookupResult.allowedAction === 'CONFIRM_OUT') &&
    !hasInsufficientStock &&
    !hasZeroTotalQuantity &&
    (!remarksRequired || confirmationRemarks.trim().length > 0);

  // Submit Confirmation
  const handleConfirmPassage = async () => {
    if (!lookupResult || !canConfirm) return;

    try {
      setSubmittingConfirmation(true);
      setConfirmationError(null);

      const itemsPayload = (lookupResult.items || []).map((item) => ({
        requestItemId: item.requestItemId,
        confirmedQuantity: Number(confirmedQuantities[item.requestItemId] ?? item.approvedQuantity),
      }));

      const res = await gateApi.confirmPassage({
        requestNo: lookupResult.requestNo,
        rowVersion: lookupResult.rowVersion,
        scanMethod,
        vehicleNumber: overrideVehicle.trim() || undefined,
        driverName: overrideDriver.trim() || undefined,
        remarks: confirmationRemarks.trim() || undefined,
        items: itemsPayload,
      });

      setConfirmationResult(res);
      // Refresh summary
      fetchSummary();
      // Re-fetch lookup to update status
      handlePerformLookup(lookupResult.requestNo, scanMethod);
    } catch (err: unknown) {
      const errRes = (err as { response?: { data?: { error?: { message?: string } } } })?.response?.data?.error?.message;
      setConfirmationError(errRes || 'Gate confirmation failed. Please verify stock levels and concurrency tokens.');
    } finally {
      setSubmittingConfirmation(false);
    }
  };

  return (
    <AppShell
      allowedRoles={['GATE_OPERATOR', 'GATE', 'ADMIN']}
      pageTitle="Gate Operations"
      pageSubtitle="Physical material verification, QR scanning, and definitive stock movement confirmation"
    >
      <div className="space-y-6 max-w-7xl mx-auto">
        {/* Top KPI Cards */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {[
            { label: 'Ready at Gate', value: summary?.readyNowCount ?? 0, icon: Clock, color: 'var(--status-overstock)', sub: 'Awaiting confirmation' },
            { label: 'IN Today',  value: summary?.completedTodayInCount ?? 0,  icon: ArrowDownToLine, color: 'var(--color-success)', sub: 'Received into inventory' },
            { label: 'OUT Today', value: summary?.completedTodayOutCount ?? 0, icon: ArrowUpFromLine,  color: 'var(--color-primary)', sub: 'Dispatched from factory' },
            { label: 'Avg Time to Gate', value: `${summary?.averageTimeToGateMinutes ?? 0}m`, icon: Clock, color: 'var(--status-low)', sub: 'Approval → gate completion' },
          ].map(kpi => {
            const Icon = kpi.icon;
            return (
              <div key={kpi.label} className="p-5 rounded-2xl relative overflow-hidden" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="flex items-center justify-between">
                  <div>
                    <p className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>{kpi.label}</p>
                    <h3 className="text-2xl font-black mt-1" style={{ color: loadingSummary ? 'var(--text-muted)' : kpi.color }}>
                      {loadingSummary ? '…' : kpi.value}
                    </h3>
                  </div>
                  <div className="w-11 h-11 rounded-xl flex items-center justify-center" style={{ background: `${kpi.color}20`, border: `1px solid ${kpi.color}40`, color: kpi.color }}>
                    <Icon className="w-5 h-5" />
                  </div>
                </div>
                <p className="mt-3 text-xs font-medium" style={{ color: 'var(--text-muted)' }}>{kpi.sub}</p>
              </div>
            );
          })}
        </div>

        {/* Gate Charts */}
        {summary && (
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
            <ChartCard
              title="Today's Gate Activity"
              subtitle="IN vs OUT confirmations completed today"
              loading={loadingSummary}
              empty={!summary || (summary.completedTodayInCount + summary.completedTodayOutCount === 0)}
              emptyMessage="No confirmations yet today."
              height={200}
              ariaLabel="Donut chart of gate IN vs OUT confirmations today"
            >
              <DonutChartViz
                data={[
                  { name: 'IN (received)',  value: summary?.completedTodayInCount ?? 0,  color: 'var(--color-success)' },
                  { name: 'OUT (dispatch)', value: summary?.completedTodayOutCount ?? 0, color: 'var(--color-primary)' },
                ].filter(d => d.value > 0)}
                height={200}
                innerRadius={50}
                outerRadius={80}
                centerLabel="total"
                centerValue={(summary?.completedTodayInCount ?? 0) + (summary?.completedTodayOutCount ?? 0)}
              />
            </ChartCard>

            <ChartCard
              title="Ready Queue vs Avg Time"
              subtitle="Current ready queue size and processing speed"
              loading={loadingSummary}
              height={200}
              ariaLabel="Bar chart of gate queue metrics"
            >
              <BarChartViz
                data={[
                  { metric: 'Ready Queue', value: summary?.readyNowCount ?? 0 },
                  { metric: 'Avg Gate Time (min)', value: summary?.averageTimeToGateMinutes ?? 0 },
                ]}
                xKey="metric"
                height={200}
                series={[{ key: 'value', label: 'Count / Minutes', color: 'var(--status-overstock)' }]}
              />
            </ChartCard>
          </div>
        )}

        {/* Tab Navigation */}
        <div className="flex items-center gap-2 border-b pb-3" style={{ borderColor: 'var(--border-base)' }}>
          <button
            onClick={() => setActiveTab('verify')}
            className={`px-4 py-2 rounded-xl text-sm font-semibold transition-all flex items-center gap-2 ${
              activeTab === 'verify'
                ? 'bg-purple-600 text-white shadow-lg shadow-purple-600/25'
                : 'hover:opacity-90'
            }`}
            style={activeTab !== 'verify' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
          >
            <QrCode className="w-4 h-4" />
            Scan & Verify
          </button>

          <button
            onClick={() => setActiveTab('queue')}
            className={`px-4 py-2 rounded-xl text-sm font-semibold transition-all flex items-center gap-2 ${
              activeTab === 'queue'
                ? 'bg-purple-600 text-white shadow-lg shadow-purple-600/25'
                : 'hover:opacity-90'
            }`}
            style={activeTab !== 'queue' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
          >
            <Clock className="w-4 h-4" />
            Ready Queue
            {summary?.readyNowCount ? (
              <span className="px-1.5 py-0.5 rounded-full text-xs bg-purple-500/20 border border-purple-500/40 text-purple-600 dark:text-purple-300 font-bold">
                {summary.readyNowCount}
              </span>
            ) : null}
          </button>

          <button
            onClick={() => setActiveTab('history')}
            className={`px-4 py-2 rounded-xl text-sm font-semibold transition-all flex items-center gap-2 ${
              activeTab === 'history'
                ? 'bg-purple-600 text-white shadow-lg shadow-purple-600/25'
                : 'hover:opacity-90'
            }`}
            style={activeTab !== 'history' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
          >
            <HistoryIcon className="w-4 h-4" />
            Gate History
          </button>
        </div>

        {/* ── TAB 1: SCAN & VERIFY ────────────────────────────────────────── */}
        {activeTab === 'verify' && (
          <div className="space-y-6">
            {/* Search / Scan Controls */}
            <div className="p-6 rounded-3xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-3">
                <div className="relative flex-1">
                  <Search className="w-5 h-5 absolute left-4 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
                  <input
                    type="text"
                    value={lookupQuery}
                    onChange={(e) => setLookupQuery(e.target.value.toUpperCase())}
                    onKeyDown={(e) => e.key === 'Enter' && handlePerformLookup()}
                    placeholder="ENTER OR SCAN REQUEST NUMBER (E.G. REQ-IN-000001)..."
                    className="w-full pl-12 pr-4 py-3 rounded-2xl font-mono focus:outline-none focus:border-purple-500 transition-colors uppercase tracking-wider text-sm"
                    style={{
                      background: 'var(--input-bg)',
                      border: '1px solid var(--input-border)',
                      color: 'var(--input-text)',
                    }}
                  />
                </div>

                <button
                  onClick={() => handlePerformLookup()}
                  disabled={loadingLookup || !lookupQuery.trim()}
                  className="px-6 py-3 bg-purple-600 hover:bg-purple-500 disabled:opacity-50 text-white font-semibold rounded-2xl transition-all flex items-center justify-center gap-2 shrink-0 text-sm shadow-lg shadow-purple-600/20"
                >
                  {loadingLookup ? <RefreshCw className="w-4 h-4 animate-spin" /> : <Search className="w-4 h-4" />}
                  Verify Request
                </button>

                <button
                  onClick={() => {
                    setScannerActive(!scannerActive);
                    setScannerError(null);
                  }}
                  className="px-5 py-3 rounded-2xl font-semibold transition-all flex items-center justify-center gap-2 shrink-0 text-sm border"
                  style={
                    scannerActive
                      ? { background: 'rgba(244, 63, 94, 0.1)', borderColor: 'rgba(244, 63, 94, 0.3)', color: '#f43f5e' }
                      : { background: 'var(--bg-elevated)', borderColor: 'var(--border-base)', color: 'var(--text-primary)' }
                  }
                >
                  {scannerActive ? <CameraOff className="w-4 h-4" /> : <Camera className="w-4 h-4" />}
                  {scannerActive ? 'Close Camera' : 'Camera Scanner'}
                </button>
              </div>

              {/* QR Camera Reader Container */}
              {scannerActive && (
                <div className="p-4 rounded-2xl flex flex-col items-center" style={{ background: 'var(--bg-elevated)', border: '1px solid rgba(168, 85, 247, 0.4)' }}>
                  <div className="text-xs font-semibold mb-3 flex items-center gap-2 text-purple-600 dark:text-purple-300">
                    <span className="w-2 h-2 rounded-full bg-purple-500 animate-ping" />
                    Point camera at request QR pass code
                  </div>
                  <div id="qr-reader-container" className="w-full max-w-sm rounded-xl overflow-hidden shadow-md" style={{ border: '2px dashed var(--border-base)' }} />
                  {scannerError && (
                    <p className="mt-3 text-xs text-rose-500 font-medium">{scannerError}</p>
                  )}
                </div>
              )}
            </div>

            {/* Error Message */}
            {lookupError && (
              <div className="p-4 rounded-2xl flex items-start gap-3" style={{ background: 'rgba(239, 68, 68, 0.08)', border: '1px solid rgba(239, 68, 68, 0.25)' }}>
                <XCircle className="w-5 h-5 text-rose-500 shrink-0 mt-0.5" />
                <div>
                  <h4 className="text-sm font-bold text-rose-600 dark:text-rose-400">Lookup Unsuccessful</h4>
                  <p className="text-xs text-rose-700/80 dark:text-rose-200/80 mt-0.5">{lookupError}</p>
                </div>
              </div>
            )}

            {/* Lookup Result Card */}
            {lookupResult && (
              <div className="rounded-3xl overflow-hidden shadow-xl space-y-6 p-6 sm:p-8" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                {/* Header Information */}
                <div className="flex flex-col md:flex-row md:items-center justify-between gap-4 pb-6 border-b" style={{ borderColor: 'var(--border-base)' }}>
                  <div>
                    <div className="flex items-center gap-2.5 flex-wrap">
                      <span className="text-xs font-mono font-bold px-3 py-1 rounded-full bg-purple-500/10 text-purple-600 dark:text-purple-300 border border-purple-500/30">
                        {lookupResult.requestNo}
                      </span>
                      <span
                        className={`text-xs font-bold px-3 py-1 rounded-full border ${
                          lookupResult.type === 'IN'
                            ? 'bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border-emerald-500/30'
                            : 'bg-cyan-500/10 text-cyan-600 dark:text-cyan-400 border-cyan-500/30'
                        }`}
                      >
                        {lookupResult.type === 'IN' ? 'INWARD RECEIPT' : 'OUTWARD DISPATCH'}
                      </span>
                      <span className="text-xs font-semibold px-2.5 py-1 rounded-full" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)' }}>
                        Status: {lookupResult.status}
                      </span>
                      <span className="text-xs" style={{ color: 'var(--text-muted)' }}>
                        v{lookupResult.rowVersion}
                      </span>
                    </div>

                    <h2 className="text-xl sm:text-2xl font-black mt-2" style={{ color: 'var(--text-primary)' }}>
                      {lookupResult.type === 'IN' ? (
                        <>Supplier: <span className="text-emerald-600 dark:text-emerald-400">{lookupResult.supplierName || 'N/A'}</span></>
                      ) : (
                        <>Destination: <span className="text-cyan-600 dark:text-cyan-400">{lookupResult.destination || 'N/A'}</span></>
                      )}
                    </h2>
                  </div>

                  {/* Scan Method Indicator */}
                  <div className="flex items-center gap-2 p-1.5 rounded-2xl" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                    <span className="text-xs px-2 font-medium" style={{ color: 'var(--text-muted)' }}>Recorded Method:</span>
                    <button
                      type="button"
                      onClick={() => setScanMethod('QR')}
                      className={`px-3 py-1 rounded-xl text-xs font-bold transition-all ${
                        scanMethod === 'QR'
                          ? 'bg-purple-600 text-white shadow'
                          : 'hover:opacity-80'
                      }`}
                      style={scanMethod !== 'QR' ? { color: 'var(--text-secondary)' } : undefined}
                    >
                      QR Scanner
                    </button>
                    <button
                      type="button"
                      onClick={() => setScanMethod('MANUAL')}
                      className={`px-3 py-1 rounded-xl text-xs font-bold transition-all ${
                        scanMethod === 'MANUAL'
                          ? 'bg-purple-600 text-white shadow'
                          : 'hover:opacity-80'
                      }`}
                      style={scanMethod !== 'MANUAL' ? { color: 'var(--text-secondary)' } : undefined}
                    >
                      Manual Entry
                    </button>
                  </div>
                </div>

                {/* Block Reason Alert (if not ready for confirmation) */}
                {lookupResult.blockReason && (
                  <div className="p-5 rounded-2xl flex items-start gap-4" style={{ background: 'rgba(245, 158, 11, 0.08)', border: '1px solid rgba(245, 158, 11, 0.3)' }}>
                    <AlertTriangle className="w-6 h-6 text-amber-500 shrink-0 mt-0.5" />
                    <div>
                      <div className="flex items-center gap-2">
                        <span className="text-xs font-black uppercase tracking-wider px-2 py-0.5 rounded bg-amber-500/20 text-amber-700 dark:text-amber-300 border border-amber-500/30">
                          {lookupResult.blockReason.code}
                        </span>
                        <h4 className="text-sm font-bold text-amber-700 dark:text-amber-200">
                          Material Passage Cannot Be Confirmed
                        </h4>
                      </div>
                      <p className="text-xs text-amber-800/90 dark:text-amber-200/90 mt-1.5 leading-relaxed">
                        {lookupResult.blockReason.message}
                      </p>
                    </div>
                  </div>
                )}

                {/* Metadata Grid */}
                <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4 p-5 rounded-2xl text-xs" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                  <div>
                    <span className="block uppercase font-medium" style={{ color: 'var(--text-muted)' }}>Requester</span>
                    <span className="font-semibold text-sm mt-0.5 block" style={{ color: 'var(--text-primary)' }}>
                      {lookupResult.requesterName || 'N/A'}
                    </span>
                  </div>

                  <div>
                    <span className="block uppercase font-medium" style={{ color: 'var(--text-muted)' }}>Approved By</span>
                    <span className="font-semibold text-sm mt-0.5 block" style={{ color: 'var(--text-primary)' }}>
                      {lookupResult.approvalSummary?.approverName || 'N/A'}
                    </span>
                  </div>

                  <div>
                    <span className="block uppercase font-medium" style={{ color: 'var(--text-muted)' }}>Approved At</span>
                    <span className="font-semibold text-sm mt-0.5 block" style={{ color: 'var(--text-primary)' }}>
                      {lookupResult.approvedAt
                        ? new Date(lookupResult.approvedAt).toLocaleString()
                        : 'N/A'}
                    </span>
                  </div>

                  <div>
                    <span className="block uppercase font-medium" style={{ color: 'var(--text-muted)' }}>Request Reason</span>
                    <span className="mt-0.5 block truncate" style={{ color: 'var(--text-secondary)' }} title={lookupResult.reason}>
                      {lookupResult.reason || 'N/A'}
                    </span>
                  </div>
                </div>

                {/* Physical Vehicle & Driver Verification */}
                <div className="p-5 rounded-2xl space-y-4" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                  <h4 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                    <Truck className="w-4 h-4 text-purple-600 dark:text-purple-400" />
                    Physical Vehicle & Driver Inspection
                  </h4>

                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                    <div>
                      <label className="text-xs font-semibold block mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                        Vehicle Number
                        {isVehicleMismatch && (
                          <span className="ml-2 text-amber-500 text-xs font-normal">
                            (Differs from approved: {lookupResult.vehicleNumber})
                          </span>
                        )}
                      </label>
                      <input
                        type="text"
                        value={overrideVehicle}
                        onChange={(e) => setOverrideVehicle(e.target.value.toUpperCase())}
                        placeholder={lookupResult.vehicleNumber || 'Enter vehicle number'}
                        className="w-full px-3.5 py-2.5 rounded-xl border text-sm font-mono focus:outline-none"
                        style={{
                          background: 'var(--input-bg)',
                          borderColor: isVehicleMismatch ? 'rgba(245, 158, 11, 0.7)' : 'var(--input-border)',
                          color: 'var(--input-text)',
                        }}
                      />
                    </div>

                    <div>
                      <label className="text-xs font-semibold block mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                        Driver Name
                        {isDriverMismatch && (
                          <span className="ml-2 text-amber-500 text-xs font-normal">
                            (Differs from approved: {lookupResult.driverName})
                          </span>
                        )}
                      </label>
                      <input
                        type="text"
                        value={overrideDriver}
                        onChange={(e) => setOverrideDriver(e.target.value)}
                        placeholder={lookupResult.driverName || 'Enter driver name'}
                        className="w-full px-3.5 py-2.5 rounded-xl border text-sm focus:outline-none"
                        style={{
                          background: 'var(--input-bg)',
                          borderColor: isDriverMismatch ? 'rgba(245, 158, 11, 0.7)' : 'var(--input-border)',
                          color: 'var(--input-text)',
                        }}
                      />
                    </div>
                  </div>
                </div>

                {/* Items & Stock Verification Table */}
                <div className="space-y-3">
                  <div className="flex items-center justify-between">
                    <h4 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                      <Boxes className="w-4 h-4 text-purple-600 dark:text-purple-400" />
                      Material Quantities & Inventory Impact
                    </h4>
                    <span className="text-xs" style={{ color: 'var(--text-muted)' }}>
                      Confirmed quantity moves physical inventory upon confirmation
                    </span>
                  </div>

                  <div className="rounded-2xl border overflow-x-auto" style={{ borderColor: 'var(--border-base)' }}>
                    <table className="w-full text-left text-xs">
                      <thead className="uppercase font-semibold border-b" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' }}>
                        <tr>
                          <th className="py-3 px-4">Material</th>
                          <th className="py-3 px-4 text-right">Requested</th>
                          <th className="py-3 px-4 text-right">Approved</th>
                          {lookupResult.type === 'OUT' && (
                            <th className="py-3 px-4 text-right">Current Stock</th>
                          )}
                          <th className="py-3 px-4 text-right w-40">Confirmed Qty</th>
                          {lookupResult.type === 'OUT' && (
                            <th className="py-3 px-4 text-center">Sufficiency</th>
                          )}
                        </tr>
                      </thead>
                      <tbody className="divide-y" style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-base)' }}>
                        {lookupResult.items?.map((item) => {
                          const confirmed =
                            confirmedQuantities[item.requestItemId] ?? item.approvedQuantity;
                          const isInsufficient =
                            lookupResult.type === 'OUT' && (item.availableStock ?? 0) < confirmed;

                          return (
                            <React.Fragment key={item.requestItemId}>
                              <tr className="transition-colors hover:opacity-90" style={{ borderBottom: '1px solid var(--border-base)' }}>
                                <td className="py-3 px-4">
                                  <div className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.materialName}</div>
                                  <div className="font-mono text-2xs mt-0.5" style={{ color: 'var(--text-muted)' }}>
                                    {item.materialCode} ({item.unitAbbreviation})
                                  </div>
                                </td>

                                <td className="py-3 px-4 text-right font-mono" style={{ color: 'var(--text-secondary)' }}>
                                  {item.requestedQuantity.toFixed(3)}
                                </td>

                                <td className="py-3 px-4 text-right font-mono font-bold" style={{ color: 'var(--text-primary)' }}>
                                  {item.approvedQuantity.toFixed(3)}
                                </td>

                                {lookupResult.type === 'OUT' && (
                                  <td className="py-3 px-4 text-right font-mono font-bold text-cyan-600 dark:text-cyan-400">
                                    {(item.availableStock ?? 0).toFixed(3)}
                                  </td>
                                )}

                                <td className="py-3 px-4 text-right">
                                  {lookupResult.allowedAction !== 'NONE' ? (
                                    <input
                                      type="number"
                                      step="0.001"
                                      min="0"
                                      max={item.approvedQuantity}
                                      value={confirmed}
                                      onChange={(e) => {
                                        const val = parseFloat(e.target.value) || 0;
                                        setConfirmedQuantities((prev) => ({
                                          ...prev,
                                          [item.requestItemId]: Math.min(item.approvedQuantity, Math.max(0, val)),
                                        }));
                                      }}
                                      className="w-32 px-3 py-1.5 rounded-lg border font-mono text-right text-xs focus:outline-none"
                                      style={{
                                        background: 'var(--input-bg)',
                                        borderColor: isInsufficient
                                          ? '#f43f5e'
                                          : confirmed < item.approvedQuantity
                                          ? '#f59e0b'
                                          : 'var(--input-border)',
                                        color: isInsufficient ? '#f43f5e' : 'var(--input-text)',
                                      }}
                                    />
                                  ) : (
                                    <span className="font-mono font-bold" style={{ color: 'var(--text-primary)' }}>
                                      {(item.confirmedQuantity ?? item.approvedQuantity).toFixed(3)}
                                    </span>
                                  )}
                                </td>

                                {lookupResult.type === 'OUT' && (
                                  <td className="py-3 px-4 text-center">
                                    {isInsufficient ? (
                                      <span className="px-2 py-0.5 rounded text-2xs font-bold bg-rose-500/20 text-rose-600 dark:text-rose-300 border border-rose-500/30">
                                        INSUFFICIENT
                                      </span>
                                    ) : (
                                      <span className="px-2 py-0.5 rounded text-2xs font-bold bg-emerald-500/20 text-emerald-600 dark:text-emerald-300 border border-emerald-500/30">
                                        SUFFICIENT
                                      </span>
                                    )}
                                  </td>
                                )}
                              </tr>

                              {lookupResult.type === 'OUT' && item.allocatedBatches && item.allocatedBatches.length > 0 && (
                                <tr key={`${item.requestItemId}-batches`} className="bg-amber-50/40 dark:bg-amber-950/20 border-b" style={{ borderColor: 'var(--border-base)' }}>
                                  <td colSpan={6} className="px-4 py-2.5">
                                    <div className="flex flex-col gap-1.5" data-testid="gate-pass-allocated-batches">
                                      <span className="text-[11px] font-semibold text-amber-700 dark:text-amber-300 flex items-center gap-1.5">
                                        <Layers className="w-3.5 h-3.5" />
                                        FEFO Allocated Batches on Gate Pass:
                                      </span>
                                      <div className="flex flex-wrap gap-2">
                                        {item.allocatedBatches.map((b) => (
                                          <span
                                            key={b.allocationId || b.batchId}
                                            data-testid="allocated-batch-chip"
                                            className="inline-flex items-center gap-2 px-2.5 py-1 rounded-lg text-xs font-mono border"
                                            style={{
                                              background: 'var(--bg-elevated)',
                                              borderColor: 'var(--border-base)',
                                              color: 'var(--text-primary)',
                                            }}
                                          >
                                            <span className="font-bold text-amber-600 dark:text-amber-400">{b.batchNo}</span>
                                            <span className="text-[11px]" style={{ color: 'var(--text-muted)' }}>
                                              ({b.storageLocationCode ? `Loc: ${b.storageLocationCode}` : 'Unassigned'})
                                            </span>
                                            <span className="font-semibold text-emerald-600 dark:text-emerald-400">
                                              Qty: {b.allocatedQuantity.toFixed(3)}
                                            </span>
                                            {b.expiryDate && (
                                              <span className="text-[10px]" style={{ color: 'var(--text-muted)' }}>
                                                Exp: {new Date(b.expiryDate).toLocaleDateString()}
                                              </span>
                                            )}
                                          </span>
                                        ))}
                                      </div>
                                    </div>
                                  </td>
                                </tr>
                              )}
                            </React.Fragment>
                          );
                        })}
                      </tbody>
                    </table>
                  </div>
                </div>

                {/* Remarks & Confirmation Actions */}
                {lookupResult.allowedAction !== 'NONE' && (
                  <div className="p-6 rounded-2xl space-y-4" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                    <div>
                      <div className="flex items-center justify-between mb-1.5">
                        <label className="text-xs font-semibold flex items-center gap-1.5" style={{ color: 'var(--text-secondary)' }}>
                          Gate Operator Remarks
                          {remarksRequired ? (
                            <span className="text-amber-500 font-bold">* Required</span>
                          ) : (
                            <span style={{ color: 'var(--text-muted)' }}>(Optional)</span>
                          )}
                        </label>

                        {remarksRequired && (
                          <span className="text-2xs text-amber-500">
                            Reason required for modified quantity or vehicle/driver deviation
                          </span>
                        )}
                      </div>
                      <textarea
                        rows={2}
                        value={confirmationRemarks}
                        onChange={(e) => setConfirmationRemarks(e.target.value)}
                        placeholder={
                          remarksRequired
                            ? 'Explain reason for reduced quantity or vehicle/driver change...'
                            : 'Enter gate remarks, seal numbers, or inspection notes...'
                        }
                        className="w-full px-4 py-2.5 rounded-xl border text-xs focus:outline-none transition-colors"
                        style={{
                          background: 'var(--input-bg)',
                          borderColor: remarksRequired && !confirmationRemarks.trim() ? '#f59e0b' : 'var(--input-border)',
                          color: 'var(--input-text)',
                        }}
                      />
                    </div>

                    {confirmationError && (
                      <div className="p-3.5 rounded-xl bg-rose-500/10 border border-rose-500/30 text-rose-600 dark:text-rose-300 text-xs flex items-center gap-2">
                        <AlertCircle className="w-4 h-4 shrink-0" />
                        <span>{confirmationError}</span>
                      </div>
                    )}

                    <div className="flex flex-col sm:flex-row items-center justify-between gap-3 pt-2">
                      <div className="text-xs flex items-center gap-2" style={{ color: 'var(--text-muted)' }}>
                        <ShieldAlert className="w-4 h-4 text-purple-600 dark:text-purple-400" />
                        <span>Confirmation immediately commits inventory transaction.</span>
                      </div>

                      <button
                        onClick={handleConfirmPassage}
                        disabled={!canConfirm || submittingConfirmation}
                        className={`w-full sm:w-auto px-8 py-3 rounded-xl font-bold text-sm text-white transition-all shadow-lg flex items-center justify-center gap-2 ${
                          lookupResult.type === 'IN'
                            ? 'bg-emerald-600 hover:bg-emerald-500 disabled:opacity-40 shadow-emerald-600/25'
                            : 'bg-cyan-600 hover:bg-cyan-500 disabled:opacity-40 shadow-cyan-600/25'
                        }`}
                      >
                        {submittingConfirmation ? (
                          <>
                            <RefreshCw className="w-4 h-4 animate-spin" />
                            Confirming Passage...
                          </>
                        ) : lookupResult.type === 'IN' ? (
                          <>
                            <CheckCircle2 className="w-4 h-4" />
                            Confirm Inward Gate Passage
                          </>
                        ) : (
                          <>
                            <CheckCircle2 className="w-4 h-4" />
                            Confirm Outward Dispatch Passage
                          </>
                        )}
                      </button>
                    </div>
                  </div>
                )}
              </div>
            )}

            {/* Success Receipt Modal */}
            {confirmationResult && (
              <div className="fixed inset-0 z-50 bg-black/60 backdrop-blur-sm flex items-center justify-center p-4">
                <div className="w-full max-w-lg rounded-3xl shadow-2xl p-6 sm:p-8 space-y-6" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                  <div className="text-center">
                    <div className="w-14 h-14 rounded-2xl bg-emerald-500/10 border border-emerald-500/30 text-emerald-500 flex items-center justify-center mx-auto mb-3">
                      <CheckCircle2 className="w-8 h-8" />
                    </div>
                    <span className="text-xs font-bold uppercase tracking-wider text-emerald-600 dark:text-emerald-400">
                      Inventory Movement Completed
                    </span>
                    <h3 className="text-xl font-black mt-1" style={{ color: 'var(--text-primary)' }}>
                      Gate Passage Confirmed
                    </h3>
                    <p className="text-xs mt-1" style={{ color: 'var(--text-secondary)' }}>
                      Request <strong className="font-mono" style={{ color: 'var(--text-primary)' }}>{confirmationResult.requestNo}</strong> marked as COMPLETED.
                    </p>
                  </div>

                  {/* Stock Changes Receipt */}
                  <div className="rounded-2xl p-4 space-y-3" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                    <h5 className="text-xs font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>
                      Stock Movement Summary
                    </h5>

                    <div className="divide-y text-xs" style={{ borderColor: 'var(--border-base)' }}>
                      {confirmationResult.itemStockChanges.map((change) => (
                        <div key={change.materialId} className="py-2 flex items-center justify-between">
                          <div>
                            <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{change.materialName}</span>
                            <span className="font-mono text-2xs block" style={{ color: 'var(--text-muted)' }}>
                              Confirmed: {change.confirmedQuantity.toFixed(3)} {change.unitAbbreviation}
                            </span>
                          </div>
                          <div className="text-right font-mono">
                            <span style={{ color: 'var(--text-muted)' }}>{change.stockBefore.toFixed(3)}</span>
                            <span className="text-purple-500 mx-1.5">&rarr;</span>
                            <span className="font-bold text-emerald-600 dark:text-emerald-400">{change.stockAfter.toFixed(3)}</span>
                          </div>
                        </div>
                      ))}
                    </div>

                    <div className="pt-2 border-t text-2xs flex justify-between" style={{ borderColor: 'var(--border-base)', color: 'var(--text-muted)' }}>
                      <span>Operator: {confirmationResult.operatorName}</span>
                      <span>{new Date(confirmationResult.confirmedAt).toLocaleTimeString()} UTC</span>
                    </div>
                  </div>

                  <div className="flex gap-3">
                    <button
                      onClick={() => setConfirmationResult(null)}
                      className="w-full py-3 bg-purple-600 hover:bg-purple-500 text-white font-semibold rounded-2xl transition-all text-sm"
                    >
                      Dismiss & Ready Next
                    </button>
                  </div>
                </div>
              </div>
            )}
          </div>
        )}

        {/* ── TAB 2: READY QUEUE ──────────────────────────────────────────── */}
        {activeTab === 'queue' && (
          <div className="space-y-4">
            {/* Filters */}
            <div className="flex flex-col sm:flex-row items-stretch sm:items-center justify-between gap-3 p-4 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="flex items-center gap-2">
                <button
                  onClick={() => setQueueTypeFilter('')}
                  className={`px-3 py-1.5 rounded-xl text-xs font-bold transition-all ${
                    queueTypeFilter === ''
                      ? 'bg-purple-600 text-white'
                      : 'hover:opacity-80'
                  }`}
                  style={queueTypeFilter !== '' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
                >
                  All Types
                </button>
                <button
                  onClick={() => setQueueTypeFilter('IN')}
                  className={`px-3 py-1.5 rounded-xl text-xs font-bold transition-all ${
                    queueTypeFilter === 'IN'
                      ? 'bg-emerald-600 text-white'
                      : 'hover:opacity-80'
                  }`}
                  style={queueTypeFilter !== 'IN' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
                >
                  IN Only
                </button>
                <button
                  onClick={() => setQueueTypeFilter('OUT')}
                  className={`px-3 py-1.5 rounded-xl text-xs font-bold transition-all ${
                    queueTypeFilter === 'OUT'
                      ? 'bg-cyan-600 text-white'
                      : 'hover:opacity-80'
                  }`}
                  style={queueTypeFilter !== 'OUT' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
                >
                  OUT Only
                </button>
              </div>

              <div className="relative">
                <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
                <input
                  type="text"
                  value={queueSearch}
                  onChange={(e) => setQueueSearch(e.target.value)}
                  placeholder="Filter queue..."
                  className="pl-9 pr-4 py-1.5 rounded-xl text-xs w-full sm:w-64 focus:outline-none focus:border-purple-500"
                  style={{
                    background: 'var(--input-bg)',
                    border: '1px solid var(--input-border)',
                    color: 'var(--input-text)',
                  }}
                />
              </div>
            </div>

            {/* Queue List */}
            {loadingQueue ? (
              <div className="p-12 text-center text-sm" style={{ color: 'var(--text-secondary)' }}>
                <RefreshCw className="w-6 h-6 animate-spin mx-auto mb-2 text-purple-600 dark:text-purple-400" />
                Loading pending gate queue...
              </div>
            ) : readyQueue.length === 0 ? (
              <div className="p-12 text-center rounded-3xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <CheckCircle2 className="w-10 h-10 text-emerald-500 mx-auto mb-2" />
                <h4 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>All Clear at Gate</h4>
                <p className="text-xs mt-1" style={{ color: 'var(--text-secondary)' }}>
                  There are currently no requests awaiting physical confirmation.
                </p>
              </div>
            ) : (
              <div className="rounded-2xl border overflow-hidden" style={{ borderColor: 'var(--border-base)' }}>
                <table className="w-full text-left text-xs">
                  <thead className="uppercase font-semibold border-b" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' }}>
                    <tr>
                      <th className="py-3 px-4">Request No</th>
                      <th className="py-3 px-4">Type</th>
                      <th className="py-3 px-4">Party / Destination</th>
                      <th className="py-3 px-4">Vehicle / Driver</th>
                      <th className="py-3 px-4 text-right">Items / Qty</th>
                      <th className="py-3 px-4">Approved At</th>
                      <th className="py-3 px-4 text-right">Action</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y" style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-base)' }}>
                    {readyQueue.map((item) => (
                      <tr key={item.requestId} className="transition-colors hover:opacity-90" style={{ borderBottom: '1px solid var(--border-base)' }}>
                        <td className="py-3 px-4 font-mono font-bold" style={{ color: 'var(--text-primary)' }}>
                          {item.requestNo}
                        </td>

                        <td className="py-3 px-4">
                          <span
                            className={`px-2 py-0.5 rounded text-2xs font-bold border ${
                              item.requestType === 'IN'
                                ? 'bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border-emerald-500/30'
                                : 'bg-cyan-500/10 text-cyan-600 dark:text-cyan-400 border-cyan-500/30'
                            }`}
                          >
                            {item.requestType}
                          </span>
                        </td>

                        <td className="py-3 px-4 font-medium" style={{ color: 'var(--text-primary)' }}>
                          {item.supplierOrDestination || 'N/A'}
                        </td>

                        <td className="py-3 px-4" style={{ color: 'var(--text-secondary)' }}>
                          <div>{item.vehicleNumber || '—'}</div>
                          <div className="text-2xs" style={{ color: 'var(--text-muted)' }}>{item.driverName || '—'}</div>
                        </td>

                        <td className="py-3 px-4 text-right font-mono">
                          <span className="font-bold" style={{ color: 'var(--text-primary)' }}>{item.totalQuantity.toFixed(2)}</span>
                          <span className="text-2xs block" style={{ color: 'var(--text-muted)' }}>({item.itemCount} items)</span>
                        </td>

                        <td className="py-3 px-4" style={{ color: 'var(--text-secondary)' }}>
                          {item.approvedAt ? new Date(item.approvedAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : '—'}
                        </td>

                        <td className="py-3 px-4 text-right">
                          <button
                            onClick={() => {
                              setLookupQuery(item.requestNo);
                              handlePerformLookup(item.requestNo);
                            }}
                            className="px-3 py-1.5 rounded-xl bg-purple-600/15 hover:bg-purple-600 text-purple-600 dark:text-purple-300 hover:text-white font-semibold text-xs border border-purple-500/30 transition-all"
                          >
                            Process Passage &rarr;
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        )}

        {/* ── TAB 3: GATE HISTORY ─────────────────────────────────────────── */}
        {activeTab === 'history' && (
          <div className="space-y-4">
            <div className="flex items-center gap-2 p-4 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <button
                onClick={() => setHistoryTypeFilter('')}
                className={`px-3 py-1.5 rounded-xl text-xs font-bold transition-all ${
                  historyTypeFilter === ''
                    ? 'bg-purple-600 text-white'
                    : 'hover:opacity-80'
                }`}
                style={historyTypeFilter !== '' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
              >
                All
              </button>
              <button
                onClick={() => setHistoryTypeFilter('IN')}
                className={`px-3 py-1.5 rounded-xl text-xs font-bold transition-all ${
                  historyTypeFilter === 'IN'
                    ? 'bg-emerald-600 text-white'
                    : 'hover:opacity-80'
                }`}
                style={historyTypeFilter !== 'IN' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
              >
                IN Confirmations
              </button>
              <button
                onClick={() => setHistoryTypeFilter('OUT')}
                className={`px-3 py-1.5 rounded-xl text-xs font-bold transition-all ${
                  historyTypeFilter === 'OUT'
                    ? 'bg-cyan-600 text-white'
                    : 'hover:opacity-80'
                }`}
                style={historyTypeFilter !== 'OUT' ? { color: 'var(--text-secondary)', background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' } : undefined}
              >
                OUT Confirmations
              </button>
            </div>

            {loadingHistory ? (
              <div className="p-12 text-center text-sm" style={{ color: 'var(--text-secondary)' }}>
                <RefreshCw className="w-6 h-6 animate-spin mx-auto mb-2 text-purple-600 dark:text-purple-400" />
                Loading transaction history...
              </div>
            ) : historyItems.length === 0 ? (
              <div className="p-12 text-center rounded-3xl text-xs" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
                No gate transactions recorded yet.
              </div>
            ) : (
              <div className="rounded-2xl border overflow-hidden" style={{ borderColor: 'var(--border-base)' }}>
                <table className="w-full text-left text-xs">
                  <thead className="uppercase font-semibold border-b" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' }}>
                    <tr>
                      <th className="py-3 px-4">Confirmed At</th>
                      <th className="py-3 px-4">Request No</th>
                      <th className="py-3 px-4">Action</th>
                      <th className="py-3 px-4">Method</th>
                      <th className="py-3 px-4">Operator</th>
                      <th className="py-3 px-4">Vehicle / Driver</th>
                      <th className="py-3 px-4 text-right">Confirmed Qty</th>
                      <th className="py-3 px-4">Remarks</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y" style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-base)' }}>
                    {historyItems.map((tx) => (
                      <tr key={tx.gateTransactionId} className="transition-colors hover:opacity-90" style={{ borderBottom: '1px solid var(--border-base)' }}>
                        <td className="py-3 px-4 whitespace-nowrap font-mono text-2xs" style={{ color: 'var(--text-muted)' }}>
                          {new Date(tx.confirmedAt).toLocaleString()}
                        </td>

                        <td className="py-3 px-4 font-mono font-bold">
                          <button
                            onClick={() => {
                              setLookupQuery(tx.requestNo);
                              handlePerformLookup(tx.requestNo);
                            }}
                            className="hover:text-purple-500 underline decoration-dotted"
                            style={{ color: 'var(--text-primary)' }}
                          >
                            {tx.requestNo}
                          </button>
                        </td>

                        <td className="py-3 px-4">
                          <span
                            className={`px-2 py-0.5 rounded text-2xs font-bold border ${
                              tx.requestType === 'IN'
                                ? 'bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border-emerald-500/30'
                                : 'bg-cyan-500/10 text-cyan-600 dark:text-cyan-400 border-cyan-500/30'
                            }`}
                          >
                            {tx.requestType}
                          </span>
                        </td>

                        <td className="py-3 px-4">
                          <span className="text-2xs font-mono px-2 py-0.5 rounded" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)' }}>
                            {tx.scanMethod}
                          </span>
                        </td>

                        <td className="py-3 px-4 font-medium" style={{ color: 'var(--text-primary)' }}>
                          {tx.gateOperatorName}
                        </td>

                        <td className="py-3 px-4" style={{ color: 'var(--text-secondary)' }}>
                          <div>{tx.vehicleNumber || '—'}</div>
                          <div className="text-2xs" style={{ color: 'var(--text-muted)' }}>{tx.driverName || '—'}</div>
                        </td>

                        <td className="py-3 px-4 text-right font-mono font-bold" style={{ color: 'var(--text-primary)' }}>
                          {tx.totalConfirmedQuantity.toFixed(3)}
                        </td>

                        <td className="py-3 px-4 italic max-w-xs truncate" style={{ color: 'var(--text-muted)' }} title={tx.remarks || ''}>
                          {tx.remarks || '—'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        )}
      </div>
    </AppShell>
  );
}

export default function GateDashboardPage() {
  return (
    <Suspense
      fallback={
        <div className="min-h-screen flex items-center justify-center text-sm" style={{ background: 'var(--bg-base)', color: 'var(--text-muted)' }}>
          Loading Gate Operations...
        </div>
      }
    >
      <GateDashboardContent />
    </Suspense>
  );
}

