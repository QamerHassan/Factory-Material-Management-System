'use client';

import React, { useEffect, useState, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { reportsApi } from '@/lib/reportsApi';
import {
  DashboardSummary,
  MovementReportResult,
  StockReportResult,
  RequestReportResult,
  MovementReportFilterParams,
  RequestReportFilterParams,
} from '@/types/reports';
import {
  BarChart3,
  TrendingUp,
  ArrowDownRight,
  ArrowUpRight,
  RefreshCw,
  AlertTriangle,
  Clock,
  ChevronLeft,
  ChevronRight,
  Download,
  Filter,
  FileText,
  Activity,
  Boxes,
} from 'lucide-react';

const formatDateTime = (dateStr: string | null) => {
  if (!dateStr) return '-';
  const d = new Date(dateStr);
  return d.toLocaleString('en-US', {
    month: 'short', day: 'numeric', year: 'numeric',
    hour: '2-digit', minute: '2-digit',
  });
};

const getStockBadgeStyle = (status: string): React.CSSProperties => {
  switch (status) {
    case 'OK': return { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' };
    case 'LOW': return { background: 'var(--color-warning-subtle)', color: 'var(--color-warning)', borderColor: 'var(--color-warning-border)' };
    case 'OUT_OF_STOCK':
    case 'OUT': return { background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' };
    case 'OVERSTOCK':
    case 'OVER': return { background: 'var(--status-dispatched-bg)', color: 'var(--status-dispatched-text)', borderColor: 'var(--status-dispatched-border)' };
    default: return { background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' };
  }
};

const getRequestStatusBadgeStyle = (status: string): React.CSSProperties => {
  if (status === 'COMPLETED') return { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' };
  if (status.startsWith('REJECTED')) return { background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' };
  if (status.includes('READY')) return { background: 'var(--color-info-subtle)', color: 'var(--color-info)', borderColor: 'var(--color-info-border)' };
  if (status.includes('PENDING')) return { background: 'var(--color-warning-subtle)', color: 'var(--color-warning)', borderColor: 'var(--color-warning-border)' };
  return { background: 'var(--bg-elevated)', color: 'var(--text-muted)', borderColor: 'var(--border-base)' };
};

export default function AdminReportsPage() {
  const [activeTab, setActiveTab] = useState<'dashboard' | 'movements' | 'stock' | 'requests'>('dashboard');

  const [dashboard, setDashboard] = useState<DashboardSummary | null>(null);
  const [dashboardLoading, setDashboardLoading] = useState(true);

  const [movementResult, setMovementResult] = useState<MovementReportResult | null>(null);
  const [movementFilters, setMovementFilters] = useState<MovementReportFilterParams>({ page: 1, pageSize: 25 });
  const [movementLoading, setMovementLoading] = useState(false);
  const [exportingMovements, setExportingMovements] = useState(false);

  const [stockResult, setStockResult] = useState<StockReportResult | null>(null);
  const [stockLoading, setStockLoading] = useState(false);
  const [exportingStock, setExportingStock] = useState(false);

  const [requestResult, setRequestResult] = useState<RequestReportResult | null>(null);
  const [requestFilters, setRequestFilters] = useState<RequestReportFilterParams>({ page: 1, pageSize: 25 });
  const [requestLoading, setRequestLoading] = useState(false);
  const [exportingRequests, setExportingRequests] = useState(false);

  const [error, setError] = useState<string | null>(null);

  const fetchDashboard = useCallback(async () => {
    setDashboardLoading(true); setError(null);
    try { const data = await reportsApi.getDashboardSummary(); setDashboard(data); }
    catch (err: any) { setError(err?.response?.data?.message || 'Failed to load dashboard metrics.'); }
    finally { setDashboardLoading(false); }
  }, []);

  const fetchMovements = useCallback(async () => {
    setMovementLoading(true); setError(null);
    try { const data = await reportsApi.getMovementReport(movementFilters); setMovementResult(data); }
    catch (err: any) { setError(err?.response?.data?.message || 'Failed to load movement report.'); }
    finally { setMovementLoading(false); }
  }, [movementFilters]);

  const fetchStock = useCallback(async () => {
    setStockLoading(true); setError(null);
    try { const data = await reportsApi.getStockReport(); setStockResult(data); }
    catch (err: any) { setError(err?.response?.data?.message || 'Failed to load stock snapshot.'); }
    finally { setStockLoading(false); }
  }, []);

  const fetchRequests = useCallback(async () => {
    setRequestLoading(true); setError(null);
    try { const data = await reportsApi.getRequestReport(requestFilters); setRequestResult(data); }
    catch (err: any) { setError(err?.response?.data?.message || 'Failed to load requests report.'); }
    finally { setRequestLoading(false); }
  }, [requestFilters]);

  useEffect(() => {
    if (activeTab === 'dashboard') fetchDashboard();
    if (activeTab === 'movements') fetchMovements();
    if (activeTab === 'stock') fetchStock();
    if (activeTab === 'requests') fetchRequests();
  }, [activeTab, fetchDashboard, fetchMovements, fetchStock, fetchRequests]);

  const handleExportMovements = async () => {
    setExportingMovements(true);
    try { await reportsApi.exportMovementsCsv(movementFilters); }
    catch { alert('Failed to export movements CSV'); }
    finally { setExportingMovements(false); }
  };

  const handleExportStock = async () => {
    setExportingStock(true);
    try { await reportsApi.exportStockCsv(); }
    catch { alert('Failed to export stock snapshot CSV'); }
    finally { setExportingStock(false); }
  };

  const handleExportRequests = async () => {
    setExportingRequests(true);
    try { await reportsApi.exportRequestsCsv(requestFilters); }
    catch { alert('Failed to export requests CSV'); }
    finally { setExportingRequests(false); }
  };

  const inputStyle: React.CSSProperties = {
    background: 'var(--input-bg)',
    border: '1px solid var(--input-border)',
    color: 'var(--input-text)',
  };

  const cardStyle: React.CSSProperties = {
    background: 'var(--bg-surface)',
    border: '1px solid var(--border-base)',
  };

  const tableHeaderStyle: React.CSSProperties = {
    background: 'var(--bg-elevated)',
    borderBottom: '1px solid var(--border-base)',
    color: 'var(--text-muted)',
  };

  const tabs = [
    { key: 'dashboard', label: 'Executive Dashboard', icon: BarChart3 },
    { key: 'movements', label: 'Material Movements (IN/OUT)', icon: Activity },
    { key: 'stock', label: 'Stock Snapshot', icon: Boxes },
    { key: 'requests', label: 'Request Lifecycle Summary', icon: FileText },
  ] as const;

  return (
    <AppShell
      allowedRoles={['ADMIN', 'MANAGER']}
      pageTitle="Reports & Analytics"
      pageSubtitle="Comprehensive factory material movement analytics, operational metrics, and data export"
    >
      <div className="space-y-6">
        {/* Navigation Tabs */}
        <div
          className="flex items-center gap-2 pb-3 overflow-x-auto"
          style={{ borderBottom: '1px solid var(--border-base)' }}
        >
          {tabs.map(({ key, label, icon: Icon }) => (
            <button
              key={key}
              onClick={() => setActiveTab(key)}
              className="inline-flex items-center gap-2 px-4 py-2 rounded-xl text-xs font-semibold transition-all whitespace-nowrap"
              style={activeTab === key
                ? { background: 'var(--color-info-subtle)', color: 'var(--color-info)', border: '1px solid var(--color-info-border)' }
                : { color: 'var(--text-muted)', border: '1px solid transparent' }
              }
            >
              <Icon className="w-4 h-4" />
              {label}
            </button>
          ))}
        </div>

        {/* TAB 1: EXECUTIVE DASHBOARD */}
        {activeTab === 'dashboard' && (
          <div className="space-y-6">
            {dashboardLoading ? (
              <div className="py-20 text-center flex items-center justify-center gap-2 text-xs" style={{ color: 'var(--text-muted)' }}>
                <RefreshCw className="w-4 h-4 animate-spin" style={{ color: 'var(--color-info)' }} />
                Aggregating analytics data...
              </div>
            ) : dashboard ? (
              <>
                {/* KPI Grid */}
                <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
                  {/* Requests Overview */}
                  <div className="rounded-2xl p-5 shadow-xl relative overflow-hidden" style={cardStyle}>
                    <div className="flex items-center justify-between">
                      <span className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Requests Overview</span>
                      <div className="p-2 rounded-xl" style={{ background: 'var(--color-info-subtle)', color: 'var(--color-info)' }}>
                        <FileText className="w-4 h-4" />
                      </div>
                    </div>
                    <div className="mt-3 flex items-baseline gap-2">
                      <span className="text-3xl font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>{dashboard.totalRequestsToday}</span>
                      <span className="text-xs" style={{ color: 'var(--text-muted)' }}>today</span>
                    </div>
                    <p className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>{dashboard.totalRequestsThisMonth} total requests created this month</p>
                  </div>

                  {/* Active Pipeline */}
                  <div className="rounded-2xl p-5 shadow-xl relative overflow-hidden" style={cardStyle}>
                    <div className="flex items-center justify-between">
                      <span className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Active Pipeline</span>
                      <div className="p-2 rounded-xl" style={{ background: 'var(--color-warning-subtle)', color: 'var(--color-warning)' }}>
                        <Clock className="w-4 h-4" />
                      </div>
                    </div>
                    <div className="mt-3 flex items-center gap-4">
                      <div>
                        <span className="text-xl font-bold" style={{ color: 'var(--color-warning)' }}>{dashboard.pendingCheckCount}</span>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--text-muted)' }}>Checks</p>
                      </div>
                      <div className="w-px h-8" style={{ background: 'var(--border-base)' }} />
                      <div>
                        <span className="text-xl font-bold" style={{ color: 'var(--color-info)' }}>{dashboard.pendingApprovalCount}</span>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--text-muted)' }}>Approvals</p>
                      </div>
                      <div className="w-px h-8" style={{ background: 'var(--border-base)' }} />
                      <div>
                        <span className="text-xl font-bold" style={{ color: 'var(--color-success)' }}>{dashboard.readyForGateCount}</span>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--text-muted)' }}>At Gate</p>
                      </div>
                    </div>
                    <p className="text-xs mt-1.5" style={{ color: 'var(--text-muted)' }}>Pending across inspection and gate stages</p>
                  </div>

                  {/* Inventory Health */}
                  <div className="rounded-2xl p-5 shadow-xl relative overflow-hidden" style={cardStyle}>
                    <div className="flex items-center justify-between">
                      <span className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Inventory Health</span>
                      <div className="p-2 rounded-xl" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)' }}>
                        <AlertTriangle className="w-4 h-4" />
                      </div>
                    </div>
                    <div className="mt-3 flex items-center gap-4">
                      <div>
                        <span className="text-xl font-bold" style={{ color: 'var(--color-danger)' }}>{dashboard.outOfStockMaterials}</span>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--color-danger)', opacity: 0.8 }}>Out of Stock</p>
                      </div>
                      <div className="w-px h-8" style={{ background: 'var(--border-base)' }} />
                      <div>
                        <span className="text-xl font-bold" style={{ color: 'var(--color-warning)' }}>{dashboard.lowStockMaterials}</span>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--color-warning)', opacity: 0.8 }}>Low Stock</p>
                      </div>
                      <div className="w-px h-8" style={{ background: 'var(--border-base)' }} />
                      <div>
                        <span className="text-xl font-bold" style={{ color: 'var(--text-secondary)' }}>{dashboard.activeMaterials}</span>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--text-muted)' }}>Active</p>
                      </div>
                    </div>
                    <p className="text-xs mt-1.5" style={{ color: 'var(--text-muted)' }}>Materials breaching inventory safety thresholds</p>
                  </div>

                  {/* Today's Movements */}
                  <div className="rounded-2xl p-5 shadow-xl relative overflow-hidden" style={cardStyle}>
                    <div className="flex items-center justify-between">
                      <span className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>Today's Movements</span>
                      <div className="p-2 rounded-xl" style={{ background: 'var(--color-success-subtle)', color: 'var(--color-success)' }}>
                        <TrendingUp className="w-4 h-4" />
                      </div>
                    </div>
                    <div className="mt-3 flex items-center justify-between">
                      <div>
                        <div className="flex items-center gap-1 font-bold text-lg" style={{ color: 'var(--color-success)' }}>
                          <ArrowDownRight className="w-4 h-4" />
                          {dashboard.movementsTodayInCount.toLocaleString()}
                        </div>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--text-muted)' }}>IN Receipts</p>
                      </div>
                      <div className="w-px h-8" style={{ background: 'var(--border-base)' }} />
                      <div>
                        <div className="flex items-center gap-1 font-bold text-lg" style={{ color: 'var(--color-info)' }}>
                          <ArrowUpRight className="w-4 h-4" />
                          {dashboard.movementsTodayOutCount.toLocaleString()}
                        </div>
                        <p className="text-[10px] uppercase" style={{ color: 'var(--text-muted)' }}>OUT Dispatches</p>
                      </div>
                    </div>
                    <p className="text-xs mt-1.5" style={{ color: 'var(--text-muted)' }}>Movement transactions confirmed at gate today</p>
                  </div>
                </div>

                {/* 7-Day Bar Chart */}
                <div className="rounded-2xl p-6 shadow-xl space-y-4" style={cardStyle}>
                  <div className="flex items-center justify-between flex-wrap gap-2">
                    <div>
                      <h3 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>7-Day Material Movement Velocity</h3>
                      <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Comparison of IN vs OUT transactions over the last 7 days</p>
                    </div>
                    <div className="flex items-center gap-4 text-xs">
                      <div className="flex items-center gap-1.5">
                        <span className="w-3 h-3 rounded" style={{ background: 'var(--color-success)' }} />
                        <span style={{ color: 'var(--text-secondary)' }}>IN Receipts</span>
                      </div>
                      <div className="flex items-center gap-1.5">
                        <span className="w-3 h-3 rounded" style={{ background: 'var(--color-info)' }} />
                        <span style={{ color: 'var(--text-secondary)' }}>OUT Dispatches</span>
                      </div>
                    </div>
                  </div>

                  <div className="pt-4 pb-2">
                    <div
                      className="grid grid-cols-7 gap-2 sm:gap-4 h-48 items-end px-2 pb-2"
                      style={{ borderBottom: '1px solid var(--border-base)' }}
                    >
                      {dashboard.last7DaysActivity.map((point) => {
                        const maxVal = Math.max(...dashboard.last7DaysActivity.map((p) => Math.max(p.inCount, p.outCount)), 1);
                        const inHeight = Math.min(100, Math.round((point.inCount / maxVal) * 100));
                        const outHeight = Math.min(100, Math.round((point.outCount / maxVal) * 100));
                        return (
                          <div key={point.date} className="flex flex-col items-center h-full justify-end group">
                            <div className="w-full flex items-end justify-center gap-1 sm:gap-2 h-full">
                              <div
                                style={{ height: `${Math.max(inHeight, 6)}%`, background: 'var(--color-success)', opacity: 0.8 }}
                                className="w-1/2 max-w-[28px] rounded-t transition-all"
                                title={`IN: ${point.inCount} movements`}
                              />
                              <div
                                style={{ height: `${Math.max(outHeight, 6)}%`, background: 'var(--color-info)', opacity: 0.8 }}
                                className="w-1/2 max-w-[28px] rounded-t transition-all"
                                title={`OUT: ${point.outCount} movements`}
                              />
                            </div>
                            <span className="text-[10px] mt-2 font-mono whitespace-nowrap" style={{ color: 'var(--text-muted)' }}>
                              {point.date.substring(5)}
                            </span>
                          </div>
                        );
                      })}
                    </div>
                  </div>
                </div>

                {/* Top Materials */}
                <div className="rounded-2xl p-6 shadow-xl space-y-4" style={cardStyle}>
                  <div>
                    <h3 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Top 5 Materials by Movement Volume</h3>
                    <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Most active materials in current monthly billing cycle</p>
                  </div>
                  <div className="overflow-x-auto">
                    <table className="w-full text-left text-xs border-collapse">
                      <thead>
                        <tr className="font-semibold uppercase tracking-wider text-[11px]" style={tableHeaderStyle}>
                          <th className="py-2.5 px-4">Code</th>
                          <th className="py-2.5 px-4">Material Name</th>
                          <th className="py-2.5 px-4 text-right">Total IN</th>
                          <th className="py-2.5 px-4 text-right">Total OUT</th>
                          <th className="py-2.5 px-4 text-right">Transactions</th>
                          <th className="py-2.5 px-4">Unit</th>
                        </tr>
                      </thead>
                      <tbody style={{ color: 'var(--text-secondary)' }}>
                        {dashboard.topMaterialsThisMonth.length === 0 ? (
                          <tr>
                            <td colSpan={6} className="py-8 text-center text-xs" style={{ color: 'var(--text-muted)' }}>
                              No material transactions recorded this month.
                            </td>
                          </tr>
                        ) : (
                          dashboard.topMaterialsThisMonth.map((mat) => (
                            <tr key={mat.materialCode} className="transition-colors" style={{ borderBottom: '1px solid var(--border-base)' }}>
                              <td className="py-2.5 px-4 font-mono font-semibold" style={{ color: 'var(--color-info)' }}>{mat.materialCode}</td>
                              <td className="py-2.5 px-4 font-medium" style={{ color: 'var(--text-primary)' }}>{mat.materialName}</td>
                              <td className="py-2.5 px-4 text-right font-mono" style={{ color: 'var(--color-success)' }}>+{mat.totalIn.toLocaleString()}</td>
                              <td className="py-2.5 px-4 text-right font-mono" style={{ color: 'var(--color-danger)' }}>-{mat.totalOut.toLocaleString()}</td>
                              <td className="py-2.5 px-4 text-right font-mono" style={{ color: 'var(--text-muted)' }}>{mat.movementCount}</td>
                              <td className="py-2.5 px-4 font-mono text-[11px]" style={{ color: 'var(--text-muted)' }}>{mat.unitAbbreviation}</td>
                            </tr>
                          ))
                        )}
                      </tbody>
                    </table>
                  </div>
                </div>
              </>
            ) : null}
          </div>
        )}

        {/* TAB 2: MOVEMENT REPORT */}
        {activeTab === 'movements' && (
          <div className="space-y-6">
            <div className="rounded-2xl p-5 shadow-xl space-y-4" style={cardStyle}>
              <div className="flex items-center justify-between flex-wrap gap-3 pb-3" style={{ borderBottom: '1px solid var(--border-base)' }}>
                <div className="flex items-center gap-2">
                  <Filter className="w-4 h-4" style={{ color: 'var(--color-info)' }} />
                  <h3 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Movement Ledger Filters</h3>
                </div>
                <div className="flex items-center gap-3">
                  <button
                    onClick={handleExportMovements}
                    disabled={exportingMovements || movementLoading}
                    className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-xl transition-all disabled:opacity-50"
                    style={{ color: 'var(--color-success)', background: 'var(--color-success-subtle)', border: '1px solid var(--color-success-border)' }}
                  >
                    <Download className={`w-3.5 h-3.5 ${exportingMovements ? 'animate-bounce' : ''}`} />
                    Export CSV
                  </button>
                  <button
                    onClick={() => fetchMovements()}
                    disabled={movementLoading}
                    className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-xl transition-all disabled:opacity-50"
                    style={{ color: 'var(--color-info)', background: 'var(--color-info-subtle)', border: '1px solid var(--color-info-border)' }}
                  >
                    <RefreshCw className={`w-3.5 h-3.5 ${movementLoading ? 'animate-spin' : ''}`} />
                    Refresh
                  </button>
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
                <div>
                  <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>Transaction Type</label>
                  <select
                    value={movementFilters.type || ''}
                    onChange={(e) => setMovementFilters((prev) => ({ ...prev, type: e.target.value || undefined, page: 1 }))}
                    className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none"
                    style={inputStyle}
                  >
                    <option value="">All Types (IN, OUT, ADJUSTMENT)</option>
                    <option value="IN">IN (Receipts)</option>
                    <option value="OUT">OUT (Dispatches)</option>
                    <option value="ADJUSTMENT">ADJUSTMENT (Reconciliation)</option>
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>From Date</label>
                  <input
                    type="date"
                    value={movementFilters.from ? movementFilters.from.substring(0, 10) : ''}
                    onChange={(e) => setMovementFilters((prev) => ({ ...prev, from: e.target.value ? new Date(e.target.value).toISOString() : undefined, page: 1 }))}
                    className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none"
                    style={inputStyle}
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>To Date</label>
                  <input
                    type="date"
                    value={movementFilters.to ? movementFilters.to.substring(0, 10) : ''}
                    onChange={(e) => setMovementFilters((prev) => ({ ...prev, to: e.target.value ? new Date(e.target.value).toISOString() : undefined, page: 1 }))}
                    className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none"
                    style={inputStyle}
                  />
                </div>
              </div>

              {movementResult && (
                <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 pt-3 text-xs" style={{ borderTop: '1px solid var(--border-base)' }}>
                  {[
                    {
                      label: 'Total Filtered IN',
                      value: movementResult.filteredMaterialUnit
                        ? `+${(movementResult.filteredMaterialTotalIn ?? 0).toLocaleString()} ${movementResult.filteredMaterialUnit}`
                        : `${movementResult.totalInCount.toLocaleString()} movements`,
                      color: 'var(--color-success)',
                    },
                    {
                      label: 'Total Filtered OUT',
                      value: movementResult.filteredMaterialUnit
                        ? `-${(movementResult.filteredMaterialTotalOut ?? 0).toLocaleString()} ${movementResult.filteredMaterialUnit}`
                        : `${movementResult.totalOutCount.toLocaleString()} movements`,
                      color: 'var(--color-info)',
                    },
                    { label: 'Total Records', value: String(movementResult.totalCount), color: 'var(--text-primary)' },
                  ].map(({ label, value, color }) => (
                    <div key={label} className="p-3 rounded-xl" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                      <span className="text-[10px] uppercase font-semibold" style={{ color: 'var(--text-muted)' }}>{label}</span>
                      <p className="text-base font-bold mt-0.5" style={{ color }}>{value}</p>
                    </div>
                  ))}
                </div>
              )}
            </div>

            <div className="rounded-2xl overflow-hidden shadow-xl" style={cardStyle}>
              <div className="overflow-x-auto">
                <table className="w-full text-left border-collapse text-xs">
                  <thead>
                    <tr className="font-semibold uppercase tracking-wider text-[11px]" style={tableHeaderStyle}>
                      <th className="py-3 px-4">Seq</th>
                      <th className="py-3 px-4">Timestamp</th>
                      <th className="py-3 px-4">Type</th>
                      <th className="py-3 px-4">Request #</th>
                      <th className="py-3 px-4">Material</th>
                      <th className="py-3 px-4">Category</th>
                      <th className="py-3 px-4 text-right">Quantity</th>
                      <th className="py-3 px-4 text-right">Balance</th>
                      <th className="py-3 px-4">Performed By</th>
                    </tr>
                  </thead>
                  <tbody style={{ color: 'var(--text-secondary)' }}>
                    {movementLoading ? (
                      <tr><td colSpan={9} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>
                        <div className="inline-flex items-center gap-2 text-xs">
                          <RefreshCw className="w-4 h-4 animate-spin" style={{ color: 'var(--color-info)' }} /> Loading material movements...
                        </div>
                      </td></tr>
                    ) : !movementResult || movementResult.items.length === 0 ? (
                      <tr><td colSpan={9} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>No movements found for the selected criteria.</td></tr>
                    ) : (
                      movementResult.items.map((row) => (
                        <tr key={row.transactionId} className="transition-colors" style={{ borderBottom: '1px solid var(--border-base)' }}>
                          <td className="py-3 px-4 font-mono text-[11px]" style={{ color: 'var(--text-muted)' }}>#{row.seq}</td>
                          <td className="py-3 px-4 font-mono text-[11px] whitespace-nowrap" style={{ color: 'var(--text-muted)' }}>{formatDateTime(row.createdAt)}</td>
                          <td className="py-3 px-4 whitespace-nowrap">
                            <span
                              className="inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-bold tracking-wide uppercase border"
                              style={row.transactionType === 'IN'
                                ? { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' }
                                : row.transactionType === 'OUT'
                                  ? { background: 'var(--color-info-subtle)', color: 'var(--color-info)', borderColor: 'var(--color-info-border)' }
                                  : { background: 'var(--color-warning-subtle)', color: 'var(--color-warning)', borderColor: 'var(--color-warning-border)' }
                              }
                            >
                              {row.transactionType}
                            </span>
                          </td>
                          <td className="py-3 px-4 font-mono whitespace-nowrap" style={{ color: 'var(--color-info)' }}>{row.requestNo}</td>
                          <td className="py-3 px-4">
                            <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{row.materialName}</span>
                            <span className="block font-mono text-[10px]" style={{ color: 'var(--text-muted)' }}>{row.materialCode}</span>
                          </td>
                          <td className="py-3 px-4" style={{ color: 'var(--text-muted)' }}>{row.categoryName}</td>
                          <td className="py-3 px-4 text-right font-mono font-bold whitespace-nowrap">
                            <span style={{ color: row.transactionType === 'IN' ? 'var(--color-success)' : row.transactionType === 'OUT' ? 'var(--color-info)' : 'var(--color-warning)' }}>
                              {row.transactionType === 'IN' ? '+' : row.transactionType === 'OUT' ? '-' : ''}
                              {row.quantity.toLocaleString()} {row.unitAbbreviation}
                            </span>
                          </td>
                          <td className="py-3 px-4 text-right font-mono whitespace-nowrap" style={{ color: 'var(--text-muted)' }}>
                            {row.quantityBefore} → <strong style={{ color: 'var(--text-primary)' }}>{row.quantityAfter}</strong>
                          </td>
                          <td className="py-3 px-4 whitespace-nowrap" style={{ color: 'var(--text-secondary)' }}>{row.performedByName}</td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>

              {movementResult && (
                <div className="p-4 flex items-center justify-between text-xs" style={{ background: 'var(--bg-elevated)', borderTop: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
                  <span>Showing {movementResult.items.length} of {movementResult.totalCount} transactions</span>
                  <div className="flex items-center gap-2">
                    <span>Page {movementResult.page} of {movementResult.totalPages}</span>
                    <div className="flex items-center gap-1">
                      <button onClick={() => setMovementFilters((prev) => ({ ...prev, page: Math.max(1, (prev.page || 1) - 1) }))} disabled={(movementFilters.page || 1) <= 1 || movementLoading} className="p-1 rounded-lg disabled:opacity-40 transition-colors" style={{ border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}><ChevronLeft className="w-4 h-4" /></button>
                      <button onClick={() => setMovementFilters((prev) => ({ ...prev, page: Math.min(movementResult.totalPages, (prev.page || 1) + 1) }))} disabled={(movementFilters.page || 1) >= movementResult.totalPages || movementLoading} className="p-1 rounded-lg disabled:opacity-40 transition-colors" style={{ border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}><ChevronRight className="w-4 h-4" /></button>
                    </div>
                  </div>
                </div>
              )}
            </div>
          </div>
        )}

        {/* TAB 3: STOCK SNAPSHOT */}
        {activeTab === 'stock' && (
          <div className="space-y-6">
            <div className="rounded-2xl p-5 shadow-xl flex items-center justify-between flex-wrap gap-4" style={cardStyle}>
              <div>
                <h3 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Current Stock Balance Snapshot</h3>
                <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Real-time inventory levels against minimum and maximum safety thresholds</p>
              </div>
              <div className="flex items-center gap-3">
                <button onClick={handleExportStock} disabled={exportingStock || stockLoading} className="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-semibold rounded-xl transition-all disabled:opacity-50" style={{ color: 'var(--color-success)', background: 'var(--color-success-subtle)', border: '1px solid var(--color-success-border)' }}>
                  <Download className={`w-3.5 h-3.5 ${exportingStock ? 'animate-bounce' : ''}`} /> Export CSV
                </button>
                <button onClick={() => fetchStock()} disabled={stockLoading} className="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-semibold rounded-xl transition-all disabled:opacity-50" style={{ color: 'var(--color-info)', background: 'var(--color-info-subtle)', border: '1px solid var(--color-info-border)' }}>
                  <RefreshCw className={`w-3.5 h-3.5 ${stockLoading ? 'animate-spin' : ''}`} /> Refresh
                </button>
              </div>
            </div>

            {stockResult && (
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-4">
                {[
                  { label: 'Total Materials', value: stockResult.totalMaterials, color: 'var(--text-primary)' },
                  { label: 'Low Stock', value: stockResult.lowStockCount, color: 'var(--color-warning)' },
                  { label: 'Out of Stock', value: stockResult.outOfStockCount, color: 'var(--color-danger)' },
                  { label: 'Overstock', value: stockResult.overStockCount, color: 'var(--status-dispatched-text)' },
                ].map(({ label, value, color }) => (
                  <div key={label} className="p-4 rounded-2xl" style={cardStyle}>
                    <span className="text-xs font-semibold uppercase" style={{ color }}>{label}</span>
                    <p className="text-2xl font-bold mt-1" style={{ color }}>{value}</p>
                  </div>
                ))}
              </div>
            )}

            <div className="rounded-2xl overflow-hidden shadow-xl" style={cardStyle}>
              <div className="overflow-x-auto">
                <table className="w-full text-left border-collapse text-xs">
                  <thead>
                    <tr className="font-semibold uppercase tracking-wider text-[11px]" style={tableHeaderStyle}>
                      <th className="py-3 px-4">Material Code</th>
                      <th className="py-3 px-4">Name</th>
                      <th className="py-3 px-4">Category</th>
                      <th className="py-3 px-4 text-right">Current Stock</th>
                      <th className="py-3 px-4 text-right">Safety Range</th>
                      <th className="py-3 px-4">Status</th>
                      <th className="py-3 px-4">Last Movement</th>
                    </tr>
                  </thead>
                  <tbody style={{ color: 'var(--text-secondary)' }}>
                    {stockLoading ? (
                      <tr><td colSpan={7} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>
                        <div className="inline-flex items-center gap-2 text-xs">
                          <RefreshCw className="w-4 h-4 animate-spin" style={{ color: 'var(--color-info)' }} /> Loading stock snapshot...
                        </div>
                      </td></tr>
                    ) : !stockResult || stockResult.items.length === 0 ? (
                      <tr><td colSpan={7} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>No material inventory found.</td></tr>
                    ) : (
                      stockResult.items.map((m) => (
                        <tr key={m.materialCode} className="transition-colors" style={{ borderBottom: '1px solid var(--border-base)' }}>
                          <td className="py-3 px-4 font-mono font-semibold" style={{ color: 'var(--color-info)' }}>{m.materialCode}</td>
                          <td className="py-3 px-4 font-semibold" style={{ color: 'var(--text-primary)' }}>{m.materialName}</td>
                          <td className="py-3 px-4" style={{ color: 'var(--text-muted)' }}>{m.categoryName}</td>
                          <td className="py-3 px-4 text-right font-mono font-bold" style={{ color: 'var(--text-primary)' }}>{m.currentStock.toLocaleString()} {m.unitAbbreviation}</td>
                          <td className="py-3 px-4 text-right font-mono text-[11px]" style={{ color: 'var(--text-muted)' }}>Min: {m.minimumStock} {m.maximumStock ? `| Max: ${m.maximumStock}` : ''}</td>
                          <td className="py-3 px-4">
                            <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-bold uppercase border" style={getStockBadgeStyle(m.stockStatus)}>
                              {m.stockStatus}
                            </span>
                          </td>
                          <td className="py-3 px-4 font-mono text-[11px] whitespace-nowrap" style={{ color: 'var(--text-muted)' }}>{formatDateTime(m.lastMovementAt)}</td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        )}

        {/* TAB 4: REQUEST LIFECYCLE SUMMARY */}
        {activeTab === 'requests' && (
          <div className="space-y-6">
            <div className="rounded-2xl p-5 shadow-xl space-y-4" style={cardStyle}>
              <div className="flex items-center justify-between flex-wrap gap-3 pb-3" style={{ borderBottom: '1px solid var(--border-base)' }}>
                <div className="flex items-center gap-2">
                  <Filter className="w-4 h-4" style={{ color: 'var(--color-info)' }} />
                  <h3 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Request Report Filters</h3>
                </div>
                <div className="flex items-center gap-3">
                  <button onClick={handleExportRequests} disabled={exportingRequests || requestLoading} className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-xl transition-all disabled:opacity-50" style={{ color: 'var(--color-success)', background: 'var(--color-success-subtle)', border: '1px solid var(--color-success-border)' }}>
                    <Download className={`w-3.5 h-3.5 ${exportingRequests ? 'animate-bounce' : ''}`} /> Export CSV
                  </button>
                  <button onClick={() => fetchRequests()} disabled={requestLoading} className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-xl transition-all disabled:opacity-50" style={{ color: 'var(--color-info)', background: 'var(--color-info-subtle)', border: '1px solid var(--color-info-border)' }}>
                    <RefreshCw className={`w-3.5 h-3.5 ${requestLoading ? 'animate-spin' : ''}`} /> Refresh
                  </button>
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-4 gap-4">
                <div>
                  <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>Request Type</label>
                  <select value={requestFilters.type || ''} onChange={(e) => setRequestFilters((prev) => ({ ...prev, type: e.target.value || undefined, page: 1 }))} className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none" style={inputStyle}>
                    <option value="">All Types (IN, OUT)</option>
                    <option value="IN">IN (Incoming)</option>
                    <option value="OUT">OUT (Outgoing)</option>
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>Status</label>
                  <select value={requestFilters.status || ''} onChange={(e) => setRequestFilters((prev) => ({ ...prev, status: e.target.value || undefined, page: 1 }))} className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none" style={inputStyle}>
                    <option value="">All Statuses</option>
                    <option value="COMPLETED">COMPLETED</option>
                    <option value="READY_FOR_GATE">READY_FOR_GATE</option>
                    <option value="PENDING_APPROVAL">PENDING_APPROVAL</option>
                    <option value="PENDING_CHECK">PENDING_CHECK</option>
                    <option value="REJECTED_CHECK">REJECTED_CHECK</option>
                    <option value="REJECTED_APPROVAL">REJECTED_APPROVAL</option>
                    <option value="REJECTED_GATE">REJECTED_GATE</option>
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>From Date</label>
                  <input type="date" value={requestFilters.from ? requestFilters.from.substring(0, 10) : ''} onChange={(e) => setRequestFilters((prev) => ({ ...prev, from: e.target.value ? new Date(e.target.value).toISOString() : undefined, page: 1 }))} className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none" style={inputStyle} />
                </div>
                <div>
                  <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>To Date</label>
                  <input type="date" value={requestFilters.to ? requestFilters.to.substring(0, 10) : ''} onChange={(e) => setRequestFilters((prev) => ({ ...prev, to: e.target.value ? new Date(e.target.value).toISOString() : undefined, page: 1 }))} className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none" style={inputStyle} />
                </div>
              </div>

              {requestResult && (
                <div className="grid grid-cols-4 gap-3 pt-3 text-xs" style={{ borderTop: '1px solid var(--border-base)' }}>
                  {[
                    { label: 'Total IN', value: requestResult.totalIn, color: 'var(--color-success)' },
                    { label: 'Total OUT', value: requestResult.totalOut, color: 'var(--color-info)' },
                    { label: 'Completed', value: requestResult.totalCompleted, color: 'var(--color-primary)' },
                    { label: 'Rejected', value: requestResult.totalRejected, color: 'var(--color-danger)' },
                  ].map(({ label, value, color }) => (
                    <div key={label} className="p-3 rounded-xl" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                      <span className="text-[10px] uppercase font-semibold" style={{ color: 'var(--text-muted)' }}>{label}</span>
                      <p className="text-base font-bold mt-0.5" style={{ color }}>{value}</p>
                    </div>
                  ))}
                </div>
              )}
            </div>

            <div className="rounded-2xl overflow-hidden shadow-xl" style={cardStyle}>
              <div className="overflow-x-auto">
                <table className="w-full text-left border-collapse text-xs">
                  <thead>
                    <tr className="font-semibold uppercase tracking-wider text-[11px]" style={tableHeaderStyle}>
                      <th className="py-3 px-4">Request #</th>
                      <th className="py-3 px-4">Type</th>
                      <th className="py-3 px-4">Status</th>
                      <th className="py-3 px-4">Requested By</th>
                      <th className="py-3 px-4">Material</th>
                      <th className="py-3 px-4 text-right">Requested Qty</th>
                      <th className="py-3 px-4 text-right">Actual Qty</th>
                      <th className="py-3 px-4 text-right">Confirmed Qty</th>
                      <th className="py-3 px-4">Requested At</th>
                      <th className="py-3 px-4">Completed At</th>
                    </tr>
                  </thead>
                  <tbody style={{ color: 'var(--text-secondary)' }}>
                    {requestLoading ? (
                      <tr><td colSpan={10} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>
                        <div className="inline-flex items-center gap-2 text-xs">
                          <RefreshCw className="w-4 h-4 animate-spin" style={{ color: 'var(--color-info)' }} /> Loading request reports...
                        </div>
                      </td></tr>
                    ) : !requestResult || requestResult.items.length === 0 ? (
                      <tr><td colSpan={10} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>No material requests found.</td></tr>
                    ) : (
                      requestResult.items.map((req, idx) => (
                        <tr key={`${req.requestNo}-${idx}`} className="transition-colors" style={{ borderBottom: '1px solid var(--border-base)' }}>
                          <td className="py-3 px-4 font-mono font-semibold" style={{ color: 'var(--color-info)' }}>{req.requestNo}</td>
                          <td className="py-3 px-4 font-semibold" style={{ color: 'var(--text-secondary)' }}>{req.requestType}</td>
                          <td className="py-3 px-4">
                            <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-bold uppercase border" style={getRequestStatusBadgeStyle(req.status)}>
                              {req.status}
                            </span>
                          </td>
                          <td className="py-3 px-4" style={{ color: 'var(--text-secondary)' }}>{req.requestedByName}</td>
                          <td className="py-3 px-4 font-medium" style={{ color: 'var(--text-primary)' }}>{req.materialName}</td>
                          <td className="py-3 px-4 text-right font-mono" style={{ color: 'var(--text-secondary)' }}>{req.requestedQty}</td>
                          <td className="py-3 px-4 text-right font-mono" style={{ color: 'var(--text-muted)' }}>{req.actualQty !== null ? req.actualQty : '-'}</td>
                          <td className="py-3 px-4 text-right font-mono font-bold" style={{ color: 'var(--color-success)' }}>{req.confirmedQty !== null ? req.confirmedQty : '-'}</td>
                          <td className="py-3 px-4 font-mono text-[11px] whitespace-nowrap" style={{ color: 'var(--text-muted)' }}>{formatDateTime(req.requestedAt)}</td>
                          <td className="py-3 px-4 font-mono text-[11px] whitespace-nowrap" style={{ color: 'var(--text-muted)' }}>{formatDateTime(req.completedAt)}</td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>

              {requestResult && (
                <div className="p-4 flex items-center justify-between text-xs" style={{ background: 'var(--bg-elevated)', borderTop: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
                  <span>Showing {requestResult.items.length} of {requestResult.totalCount} items</span>
                  <div className="flex items-center gap-2">
                    <span>Page {requestResult.page} of {requestResult.totalPages}</span>
                    <div className="flex items-center gap-1">
                      <button onClick={() => setRequestFilters((prev) => ({ ...prev, page: Math.max(1, (prev.page || 1) - 1) }))} disabled={(requestFilters.page || 1) <= 1 || requestLoading} className="p-1 rounded-lg disabled:opacity-40 transition-colors" style={{ border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}><ChevronLeft className="w-4 h-4" /></button>
                      <button onClick={() => setRequestFilters((prev) => ({ ...prev, page: Math.min(requestResult.totalPages, (prev.page || 1) + 1) }))} disabled={(requestFilters.page || 1) >= requestResult.totalPages || requestLoading} className="p-1 rounded-lg disabled:opacity-40 transition-colors" style={{ border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}><ChevronRight className="w-4 h-4" /></button>
                    </div>
                  </div>
                </div>
              )}
            </div>
          </div>
        )}
      </div>
    </AppShell>
  );
}
