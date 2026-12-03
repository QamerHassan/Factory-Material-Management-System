'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { useAuth } from '@/contexts/AuthContext';
import { approvalsApi } from '@/lib/approvalsApi';
import { api } from '@/lib/api';
import { ApprovalSummary, PendingApproval } from '@/types/approvals';
import { RequestTypeBadge } from '@/components/common/RequestBadges';
import { ChartCard } from '@/components/charts/ChartCard';
import { BarChartViz, DonutChartViz, LineChartViz } from '@/components/charts/ChartPrimitives';
import {
  CheckCircle, XCircle, FileCheck2, Clock, TrendingUp,
  ArrowRight, AlertTriangle, Loader2, History, ListChecks,
  AlertCircle, Warehouse, RefreshCw,
} from 'lucide-react';
import { useRouter } from 'next/navigation';

export default function ManagerDashboardPage() {
  const { user } = useAuth();
  const router = useRouter();
  const [summary, setSummary] = useState<ApprovalSummary | null>(null);
  const [recentPending, setRecentPending] = useState<PendingApproval[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  // Dashboard analytics from reports endpoint
  const [dashSummary, setDashSummary] = useState<any>(null);
  const [dashLoading, setDashLoading] = useState(true);
  const [dashError, setDashError] = useState<string | null>(null);

  const loadData = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const [sum, pend] = await Promise.all([
        approvalsApi.getSummary(),
        approvalsApi.getPending({ pageSize: 5 }),
      ]);
      setSummary(sum);
      setRecentPending(pend?.items || []);
    } catch (e: any) {
      setError(e.response?.data?.message || 'Failed to load manager dashboard summary.');
    } finally {
      setLoading(false);
    }
  }, []);

  const loadDash = useCallback(async () => {
    try {
      setDashLoading(true);
      setDashError(null);
      const res = await api.get('/v1/reports/dashboard');
      setDashSummary(res.data.data);
    } catch {
      setDashError('Could not load analytics.');
    } finally {
      setDashLoading(false);
    }
  }, []);

  useEffect(() => {
    loadData();
    loadDash();
    const interval = setInterval(loadData, 30000);
    return () => clearInterval(interval);
  }, [loadData, loadDash]);

  const formatWait = (mins: number) => {
    if (mins < 60) return `${Math.round(mins)}m`;
    const h = Math.floor(mins / 60);
    const m = Math.round(mins % 60);
    return `${h}h ${m}m`;
  };

  // Chart data
  const approvalDonutData = summary
    ? [
        { name: 'Pending',  value: summary.pendingCount,    color: 'var(--chart-pending)' },
        { name: 'Approved', value: summary.approvedToday,   color: 'var(--color-success)' },
        { name: 'Rejected', value: summary.rejectedToday,   color: 'var(--color-danger)'  },
      ].filter(d => d.value > 0)
    : [];

  const stockStatusData = dashSummary
    ? [
        { name: 'Low Stock',    count: dashSummary.lowStockMaterials,   color: 'var(--status-low)' },
        { name: 'Out of Stock', count: dashSummary.outOfStockMaterials, color: 'var(--status-out)' },
        { name: 'Overstock',    count: dashSummary.overstockMaterials,  color: 'var(--status-overstock)' },
      ]
    : [];

  const activityData = dashSummary?.last7DaysActivity?.map((d: any) => ({
    date: d.date.slice(5),
    In: d.inCount,
    Out: d.outCount,
  })) ?? [];

  return (
    <AppShell
      allowedRoles={['MANAGER', 'ADMIN']}
      pageTitle="Manager Approvals"
      pageSubtitle="Authorize checked material transfers, review discrepancies, advance gate passes"
    >
      <div className="space-y-6">
        {/* Welcome Banner */}
        <div
          className="p-6 sm:p-8 rounded-3xl flex flex-col sm:flex-row justify-between items-start sm:items-center gap-4"
          style={{ background: 'linear-gradient(135deg, var(--bg-surface) 0%, var(--bg-elevated) 100%)', border: '1px solid var(--border-base)' }}
        >
          <div>
            <div className="flex items-center gap-2">
              <span className="text-xs font-bold uppercase tracking-wider px-3 py-1 rounded-full"
                style={{ background: 'rgba(16,185,129,0.1)', color: 'var(--color-success)', border: '1px solid rgba(16,185,129,0.2)' }}>
                Department Approver
              </span>
              <span className="text-[11px] font-mono" style={{ color: 'var(--text-muted)' }}>
                {user?.department || 'Operations Department'}
              </span>
            </div>
            <h2 className="mt-3 text-2xl sm:text-3xl font-extrabold" style={{ color: 'var(--text-primary)' }}>
              Welcome, {user?.fullName || user?.username}
            </h2>
            <p className="mt-2 text-sm max-w-2xl" style={{ color: 'var(--text-secondary)' }}>
              Inspectors have verified physical quantities. Your authorization advances requests to gate passage.
            </p>
          </div>
          <button
            onClick={loadData}
            disabled={loading}
            className="flex items-center gap-2 px-4 py-2 rounded-xl text-xs font-semibold transition-all shrink-0 min-h-[44px]"
            style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', border: '1px solid var(--border-base)' }}
          >
            <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin' : ''}`} style={{ color: loading ? 'var(--color-success)' : undefined }} />
            Refresh
          </button>
        </div>

        {error && (
          <div className="p-4 rounded-2xl flex items-center gap-2 text-xs"
            style={{ background: 'rgba(244,63,94,0.1)', border: '1px solid rgba(244,63,94,0.2)', color: 'var(--color-danger)' }}>
            <AlertCircle className="w-4 h-4 flex-shrink-0" />
            {error}
          </div>
        )}

        {/* KPI Cards */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
          {[
            { label: 'Pending Authorization', value: summary?.pendingCount ?? 0, icon: Clock,     color: 'var(--chart-out)', href: '/manager/pending' },
            { label: 'Approved Today',         value: summary?.approvedToday ?? 0,  icon: CheckCircle, color: 'var(--color-success)', href: '/manager/history?action=APPROVED' },
            { label: 'Rejected Today',         value: summary?.rejectedToday ?? 0,  icon: XCircle,  color: 'var(--color-danger)',  href: '/manager/history?action=REJECTED' },
            { label: 'Avg Queue Wait',         value: formatWait(summary?.avgWaitMinutes ?? 0), icon: TrendingUp, color: 'var(--color-primary)', href: '/manager/pending' },
          ].map(kpi => {
            const Icon = kpi.icon;
            return (
              <Link key={kpi.label} href={kpi.href}
                className="p-5 rounded-2xl transition-all hover:scale-[1.02] space-y-2"
                style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
                aria-label={`${kpi.label}: ${kpi.value}`}>
                <div className="flex items-center justify-between text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>
                  <span>{kpi.label}</span>
                  <Icon className="w-4 h-4" style={{ color: kpi.color }} />
                </div>
                {loading && !summary
                  ? <Loader2 className="w-6 h-6 animate-spin" style={{ color: 'var(--text-muted)' }} />
                  : <div className="text-3xl font-extrabold tabular-nums" style={{ color: 'var(--text-primary)' }}>{kpi.value}</div>
                }
              </Link>
            );
          })}
        </div>

        {/* Charts Row */}
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <ChartCard
            title="Today's Approval Breakdown"
            subtitle="Pending vs approved vs rejected (click slice to filter history)"
            loading={loading}
            empty={approvalDonutData.length === 0}
            emptyMessage="No approval data for today yet."
            height={220}
            ariaLabel="Donut chart of today's approval outcomes"
          >
            <DonutChartViz
              data={approvalDonutData}
              height={220}
              centerLabel="total"
              centerValue={approvalDonutData.reduce((s, d) => s + d.value, 0)}
              onSliceClick={(s) => {
                if (s.name === 'Pending') router.push('/manager/pending');
                else router.push(`/manager/history?action=${s.name.toUpperCase()}`);
              }}
            />
          </ChartCard>

          <ChartCard
            title="7-Day Movement Activity"
            subtitle="Factory IN vs OUT movement counts (not quantities)"
            loading={dashLoading}
            error={dashError}
            onRetry={loadDash}
            empty={activityData.length === 0}
            height={220}
            ariaLabel="Line chart of daily IN and OUT movement counts"
          >
            <LineChartViz
              data={activityData}
              xKey="date"
              height={220}
              series={[
                { key: 'In',  label: 'IN Movements',  color: 'var(--chart-in)'  },
                { key: 'Out', label: 'OUT Movements', color: 'var(--chart-out)' },
              ]}
            />
          </ChartCard>
        </div>

        {/* Stock Alerts Chart */}
        {dashSummary && (stockStatusData.some(d => d.count > 0)) && (
          <ChartCard
            title="Stock Alert Distribution"
            subtitle="Materials requiring attention (click bar to view filtered inventory)"
            loading={dashLoading}
            error={dashError}
            onRetry={loadDash}
            empty={stockStatusData.every(d => d.count === 0)}
            height={180}
            ariaLabel="Bar chart of materials by stock alert status"
          >
            <BarChartViz
              data={stockStatusData.map(d => ({ status: d.name, Count: d.count }))}
              xKey="status"
              height={180}
              series={[{ key: 'Count', label: 'Materials', color: 'var(--chart-out)' }]}
            />
          </ChartCard>
        )}

        {/* Quick Nav */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {[
            { href: '/manager/inventory', label: 'Stock & Inventory', sub: 'Live balances & ledger',       color: 'var(--chart-out)',     icon: Warehouse },
            { href: '/manager/pending',   label: 'Pending Approvals', sub: `${summary?.pendingCount ?? 0} requests waiting`, color: 'var(--color-success)', icon: FileCheck2 },
            { href: '/manager/history',   label: 'Approval History',  sub: 'Review past decisions',        color: 'var(--color-primary)', icon: History },
            { href: '/manager/requests',  label: 'All Requests',      sub: 'Read-only plant requests',     color: 'var(--text-muted)',    icon: ListChecks },
          ].map(c => {
            const Icon = c.icon;
            return (
              <Link key={c.href} href={c.href}
                className="p-5 rounded-2xl flex items-center justify-between group min-h-[56px] transition-all hover:scale-[1.01]"
                style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="flex items-center gap-3">
                  <div className="p-2.5 rounded-xl" style={{ background: `${c.color}20`, color: c.color }}>
                    <Icon className="w-5 h-5" />
                  </div>
                  <div>
                    <h4 className="text-sm font-bold" style={{ color: 'var(--text-primary)' }}>{c.label}</h4>
                    <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>{c.sub}</p>
                  </div>
                </div>
                <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" style={{ color: 'var(--text-muted)' }} />
              </Link>
            );
          })}
        </div>

        {/* Pending Approvals Table */}
        <div className="p-6 rounded-2xl space-y-4" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="flex items-center justify-between">
            <h3 className="text-base font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <FileCheck2 className="w-5 h-5" style={{ color: 'var(--color-success)' }} />
              Pending Approvals Queue
            </h3>
            <Link href="/manager/pending"
              className="text-xs font-semibold flex items-center gap-1 transition-colors min-h-[44px] inline-flex items-center"
              style={{ color: 'var(--color-success)' }}>
              View Full Queue ({summary?.pendingCount ?? 0}) <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>

          {loading && recentPending.length === 0 ? (
            <div className="flex items-center justify-center py-12 gap-2 text-sm" style={{ color: 'var(--text-secondary)' }}>
              <Loader2 className="w-5 h-5 animate-spin" /> Loading pending requests…
            </div>
          ) : recentPending.length === 0 ? (
            <div className="text-center py-12 rounded-xl border border-dashed" style={{ borderColor: 'var(--border-base)' }}>
              <CheckCircle className="w-10 h-10 mx-auto mb-3" style={{ color: 'rgba(16,185,129,0.4)' }} />
              <p className="text-sm font-medium" style={{ color: 'var(--text-primary)' }}>All pending requests are approved</p>
              <p className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>New requests will appear here after inspector checks</p>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-xs">
                <thead>
                  <tr className="text-left" style={{ borderBottom: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
                    {['Request', 'Requester', 'Inspected By', 'Items & Variance', 'Waiting', 'Action'].map(h => (
                      <th key={h} className={`pb-3 pr-4 font-semibold ${h === 'Action' ? 'text-right' : ''}`}>{h}</th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {recentPending.map((req) => (
                    <tr key={req.id} className="transition-colors" style={{ borderBottom: '1px solid var(--border-muted)' }}>
                      <td className="py-3 pr-4">
                        <div className="flex items-center gap-2">
                          <RequestTypeBadge type={req.requestType} />
                          <span className="font-mono font-bold" style={{ color: 'var(--text-primary)' }}>{req.requestNo}</span>
                        </div>
                      </td>
                      <td className="py-3 pr-4" style={{ color: 'var(--text-primary)' }}>{req.requestedByName}</td>
                      <td className="py-3 pr-4" style={{ color: 'var(--text-secondary)' }}>{req.checkedByName || '—'}</td>
                      <td className="py-3 pr-4">
                        <div className="flex items-center gap-1.5 flex-wrap">
                          <span style={{ color: 'var(--text-primary)' }}>{req.itemCount} items</span>
                          {req.hasVariance ? (
                            <span className="inline-flex items-center gap-1 text-[10px] font-bold px-2 py-0.5 rounded-full"
                              style={{ background: 'rgba(245,158,11,0.15)', color: 'var(--status-low)', border: '1px solid rgba(245,158,11,0.3)' }}>
                              <AlertTriangle className="w-3 h-3" /> Δ {req.totalVarianceQty}
                            </span>
                          ) : (
                            <span className="text-[10px] font-semibold px-2 py-0.5 rounded-full"
                              style={{ background: 'var(--bg-elevated)', color: 'var(--text-muted)', border: '1px solid var(--border-base)' }}>
                              Matched
                            </span>
                          )}
                        </div>
                      </td>
                      <td className="py-3 pr-4">
                        <span className="inline-flex items-center gap-1 text-[10px] font-semibold px-2 py-0.5 rounded-full"
                          style={
                            req.waitingMinutes < 60
                              ? { background: 'rgba(16,185,129,0.15)', color: 'var(--color-success)', border: '1px solid rgba(16,185,129,0.3)' }
                              : req.waitingMinutes < 240
                              ? { background: 'rgba(245,158,11,0.15)', color: 'var(--status-low)', border: '1px solid rgba(245,158,11,0.3)' }
                              : { background: 'rgba(244,63,94,0.15)', color: 'var(--color-danger)', border: '1px solid rgba(244,63,94,0.3)' }
                          }>
                          <Clock className="w-3 h-3" /> {req.waitingDuration}
                        </span>
                      </td>
                      <td className="py-3 text-right">
                        <Link href={`/manager/pending/${req.id}`}
                          className="inline-flex items-center gap-1 px-3 py-1.5 rounded-xl font-semibold text-xs transition-all min-h-[44px]"
                          style={{ background: 'rgba(16,185,129,0.15)', color: 'var(--color-success)', border: '1px solid rgba(16,185,129,0.3)' }}>
                          Review & Decide →
                        </Link>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </div>
    </AppShell>
  );
}
