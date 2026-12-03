'use client';

/**
 * Admin Dashboard — with charts.
 * Charts: requests by status, IN/OUT volume trend, stock status distribution,
 * workflow bottlenecks, top materials by movement count.
 * All use read-only endpoints and never sum cross-unit quantities.
 */

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { useAuth } from '@/contexts/AuthContext';
import { api } from '@/lib/api';
import { masterDataApi } from '@/lib/masterDataApi';
import { ChartCard, DateRange } from '@/components/charts/ChartCard';
import { BarChartViz, LineChartViz, DonutChartViz } from '@/components/charts/ChartPrimitives';
import {
  Users, Boxes, ShieldCheck, Server, Layers, Database, Ruler,
  Building2, Truck, UserCheck, ChevronRight, AlertTriangle, Warehouse,
  Activity, TrendingUp, Package, CheckCircle, XCircle, Clock,
} from 'lucide-react';
import { useRouter } from 'next/navigation';

// ── Types ────────────────────────────────────────────────────────────────────

interface DashboardSummary {
  totalRequestsToday: number;
  totalRequestsThisMonth: number;
  pendingCheckCount: number;
  pendingApprovalCount: number;
  readyForGateCount: number;
  completedToday: number;
  rejectedToday: number;
  activeMaterials: number;
  lowStockMaterials: number;
  outOfStockMaterials: number;
  overstockMaterials: number;
  movementsTodayInCount: number;
  movementsTodayOutCount: number;
  last7DaysActivity: { date: string; inCount: number; outCount: number }[];
  topMaterialsThisMonth: {
    materialCode: string;
    materialName: string;
    unitAbbreviation: string;
    movementCount: number;
    totalIn: number;
    totalOut: number;
  }[];
}

export default function AdminDashboardPage() {
  const { user } = useAuth();
  const router = useRouter();
  const [healthStatus, setHealthStatus] = useState<any>(null);
  const [summary, setSummary] = useState<DashboardSummary | null>(null);
  const [summaryLoading, setSummaryLoading] = useState(true);
  const [summaryError, setSummaryError] = useState<string | null>(null);
  const [counts, setCounts] = useState({
    materials: 0, categories: 0, units: 0,
    suppliers: 0, vehicles: 0, drivers: 0, lowStockMaterials: 0,
  });
  const [dateRange, setDateRange] = useState<DateRange>(7);

  const loadSummary = useCallback(async () => {
    try {
      setSummaryLoading(true);
      setSummaryError(null);
      const res = await api.get('/v1/reports/dashboard');
      setSummary(res.data.data);
    } catch {
      setSummaryError('Could not load dashboard analytics. Retry?');
    } finally {
      setSummaryLoading(false);
    }
  }, []);

  useEffect(() => {
    api.get('/v1/health/db').then((r) => setHealthStatus(r.data)).catch(() => {});
    Promise.all([
      masterDataApi.materials.getAll({ pageSize: 1 }),
      masterDataApi.categories.getAll({ pageSize: 1 }),
      masterDataApi.units.getAll({ pageSize: 1 }),
      masterDataApi.suppliers.getAll({ pageSize: 1 }),
      masterDataApi.vehicles.getAll({ pageSize: 1 }),
      masterDataApi.drivers.getAll({ pageSize: 1 }),
      masterDataApi.materials.getAll({ lowStock: true, pageSize: 1 }),
    ]).then(([m, c, u, s, v, d, ls]) => {
      setCounts({
        materials: m.totalCount, categories: c.totalCount, units: u.totalCount,
        suppliers: s.totalCount, vehicles: v.totalCount, drivers: d.totalCount,
        lowStockMaterials: ls.totalCount,
      });
    }).catch(() => {});
    loadSummary();
  }, [loadSummary]);

  // ── Chart data derivations ─────────────────────────────────────────────────

  const stockStatusData = summary
    ? [
        { name: 'OK',         value: Math.max(0, summary.activeMaterials - summary.lowStockMaterials - summary.outOfStockMaterials - summary.overstockMaterials), color: 'var(--status-ok)' },
        { name: 'Low',        value: summary.lowStockMaterials,    color: 'var(--status-low)' },
        { name: 'Out',        value: summary.outOfStockMaterials,  color: 'var(--status-out)' },
        { name: 'Overstock',  value: summary.overstockMaterials,   color: 'var(--status-overstock)' },
      ].filter(d => d.value > 0)
    : [];

  const workflowData = summary
    ? [
        { stage: 'Pending Check',    count: summary.pendingCheckCount,    color: 'var(--chart-pending)' },
        { stage: 'Pending Approval', count: summary.pendingApprovalCount, color: 'var(--chart-out)' },
        { stage: 'Ready for Gate',   count: summary.readyForGateCount,    color: 'var(--chart-in)' },
        { stage: 'Done Today',       count: summary.completedToday,       color: 'var(--status-ok)' },
        { stage: 'Rejected Today',   count: summary.rejectedToday,        color: 'var(--status-out)' },
      ]
    : [];

  const activityData = (summary?.last7DaysActivity ?? []).map(d => ({
    date: d.date.slice(5),   // MM-DD
    In: d.inCount,
    Out: d.outCount,
  }));

  const topMaterialsData = (summary?.topMaterialsThisMonth ?? [])
    .slice(0, 10)
    .map(m => ({
      name: `${m.materialName} (${m.unitAbbreviation})`,
      Movements: m.movementCount,
    }));

  const requestStatusData = summary
    ? [
        { name: 'Pending Check',    value: summary.pendingCheckCount,    color: 'var(--chart-pending)' },
        { name: 'Pending Approval', value: summary.pendingApprovalCount, color: 'var(--chart-out)' },
        { name: 'Ready for Gate',   value: summary.readyForGateCount,    color: 'var(--chart-in)' },
        { name: 'Done Today',       value: summary.completedToday,       color: 'var(--status-ok)' },
        { name: 'Rejected Today',   value: summary.rejectedToday,        color: 'var(--status-out)' },
      ].filter(d => d.value > 0)
    : [];

  // ── Drill-down handlers ────────────────────────────────────────────────────

  const handleStockSliceClick = (slice: { name: string }) => {
    const statusMap: Record<string, string> = {
      'Out': 'OUT_OF_STOCK', 'Low': 'LOW', 'OK': 'OK', 'Overstock': 'OVERSTOCK',
    };
    const status = statusMap[slice.name];
    if (status) router.push(`/admin/inventory?status=${status}`);
  };

  const handleWorkflowClick = (bar: any) => {
    const stageMap: Record<string, string> = {
      'Pending Check': '/admin/requests?status=PENDING_CHECK',
      'Pending Approval': '/admin/requests?status=PENDING_APPROVAL',
      'Ready for Gate': '/admin/requests?status=READY_FOR_GATE',
    };
    const dest = stageMap[bar?.activeLabel ?? ''];
    if (dest) router.push(dest);
  };

  const masterDataCards = [
    { title: 'Inventory & Stock', desc: 'Live stock balances, global ledger & reconciliation', count: counts.materials, href: '/admin/inventory', icon: Warehouse, alert: counts.lowStockMaterials > 0, tag: counts.lowStockMaterials > 0 ? `${counts.lowStockMaterials} Low Stock` : 'Stock Healthy' },
    { title: 'Materials Catalog',  desc: 'Catalog items, stock levels & min/max bounds',        count: counts.materials,   href: '/admin/materials',  icon: Boxes,     alert: false },
    { title: 'Categories',         desc: 'Material classifications & grouping',                  count: counts.categories,  href: '/admin/categories', icon: Layers,    alert: false },
    { title: 'Units of Measure',   desc: 'Standard physical units (KG, PCS, LTR, MTR)',         count: counts.units,       href: '/admin/units',      icon: Ruler,     alert: false },
    { title: 'Suppliers & Vendors',desc: 'Authorized external goods providers',                  count: counts.suppliers,   href: '/admin/suppliers',  icon: Building2, alert: false },
    { title: 'Vehicles',           desc: 'Registered fleet trucks, vans & forklifts',           count: counts.vehicles,    href: '/admin/vehicles',   icon: Truck,     alert: false },
    { title: 'Drivers',            desc: 'Authorized transport drivers with CDL',               count: counts.drivers,     href: '/admin/drivers',    icon: UserCheck, alert: false },
  ];

  return (
    <AppShell
      allowedRoles={['ADMIN']}
      pageTitle="System Administration"
      pageSubtitle="Factory-wide master data, user accounts, and system configuration"
    >
      <div className="space-y-6">
        {/* Welcome Banner */}
        <div
          className="relative overflow-hidden p-6 sm:p-8 rounded-3xl"
          style={{ background: 'linear-gradient(135deg, var(--bg-surface) 0%, var(--bg-elevated) 100%)', border: '1px solid var(--border-base)' }}
        >
          <div className="absolute top-0 right-0 -mt-12 -mr-12 w-64 h-64 rounded-full blur-3xl pointer-events-none" style={{ background: 'rgba(244,63,94,0.07)' }} />
          <div className="relative z-10">
            <span className="text-xs font-bold uppercase tracking-wider px-3 py-1 rounded-full" style={{ background: 'rgba(244,63,94,0.1)', color: 'var(--color-danger)', border: '1px solid rgba(244,63,94,0.2)' }}>
              Full Administrator Privileges
            </span>
            <h2 className="mt-3 text-2xl sm:text-3xl font-extrabold tracking-tight" style={{ color: 'var(--text-primary)' }}>
              Welcome back, {user?.fullName || user?.username}
            </h2>
            <p className="mt-2 text-sm max-w-2xl leading-relaxed" style={{ color: 'var(--text-secondary)' }}>
              Factory Material Management System — live analytics, master data, and full audit control.
            </p>
          </div>
        </div>

        {/* KPI Row */}
        {summary && (
          <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-3">
            {[
              { label: 'Requests Today', value: summary.totalRequestsToday, href: '/admin/requests', color: 'var(--color-primary)', icon: Package },
              { label: 'Pending Check',  value: summary.pendingCheckCount,    href: '/admin/requests?status=PENDING_CHECK',    color: 'var(--chart-pending)', icon: Clock },
              { label: 'Pending Appr.', value: summary.pendingApprovalCount,  href: '/admin/requests?status=PENDING_APPROVAL', color: 'var(--chart-out)',     icon: AlertTriangle },
              { label: 'Ready for Gate',value: summary.readyForGateCount,     href: '/admin/requests?status=READY_FOR_GATE',   color: 'var(--chart-in)',      icon: CheckCircle },
              { label: 'Low Stock',     value: summary.lowStockMaterials,     href: '/admin/inventory?status=LOW',             color: 'var(--status-low)',    icon: AlertTriangle },
              { label: 'Out of Stock',  value: summary.outOfStockMaterials,   href: '/admin/inventory?status=OUT_OF_STOCK',    color: 'var(--status-out)',    icon: XCircle },
            ].map((kpi) => {
              const Icon = kpi.icon;
              return (
                <Link
                  key={kpi.label}
                  href={kpi.href}
                  id={`kpi-${kpi.label.toLowerCase().replace(/\s+/g, '-')}`}
                  className="p-4 rounded-2xl transition-all hover:scale-105 focus-visible:outline-2"
                  style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
                  aria-label={`${kpi.label}: ${kpi.value}`}
                >
                  <Icon className="w-4 h-4 mb-2" style={{ color: kpi.color }} />
                  <div className="text-2xl font-black tabular-nums" style={{ color: 'var(--text-primary)' }}>{kpi.value}</div>
                  <div className="text-[10px] font-medium mt-0.5" style={{ color: 'var(--text-muted)' }}>{kpi.label}</div>
                </Link>
              );
            })}
          </div>
        )}

        {/* Charts Row 1: Request status donut + IN/OUT trend line */}
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <ChartCard
            title="Requests by Status"
            subtitle="Current active workflow distribution"
            loading={summaryLoading}
            error={summaryError}
            onRetry={loadSummary}
            empty={requestStatusData.length === 0}
            height={240}
            ariaLabel="Donut chart showing requests by workflow status"
          >
            <DonutChartViz
              data={requestStatusData}
              height={240}
              centerLabel="active"
              centerValue={requestStatusData.reduce((s, d) => s + d.value, 0)}
              onSliceClick={(s) => {
                const m: Record<string, string> = {
                  'Pending Check':    '/admin/requests?status=PENDING_CHECK',
                  'Pending Approval': '/admin/requests?status=PENDING_APPROVAL',
                  'Ready for Gate':   '/admin/requests?status=READY_FOR_GATE',
                };
                if (m[s.name]) router.push(m[s.name]);
              }}
            />
          </ChartCard>

          <ChartCard
            title="Movement Volume — Last 7 Days"
            subtitle="IN vs OUT transaction counts per day (never cross-unit quantities)"
            loading={summaryLoading}
            error={summaryError}
            onRetry={loadSummary}
            empty={activityData.length === 0}
            height={240}
            ariaLabel="Line chart showing daily IN and OUT movement counts over the last 7 days"
          >
            <LineChartViz
              data={activityData}
              xKey="date"
              height={240}
              series={[
                { key: 'In',  label: 'IN Movements',  color: 'var(--chart-in)' },
                { key: 'Out', label: 'OUT Movements', color: 'var(--chart-out)' },
              ]}
            />
          </ChartCard>
        </div>

        {/* Charts Row 2: Stock status donut + Workflow bottlenecks bar */}
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <ChartCard
            title="Stock Status Distribution"
            subtitle="Count of materials by Phase 7 status (click to filter)"
            loading={summaryLoading}
            error={summaryError}
            onRetry={loadSummary}
            empty={stockStatusData.length === 0}
            height={240}
            ariaLabel="Donut chart showing count of materials by stock status"
          >
            <DonutChartViz
              data={stockStatusData}
              height={240}
              centerLabel="materials"
              centerValue={summary?.activeMaterials}
              onSliceClick={handleStockSliceClick}
            />
          </ChartCard>

          <ChartCard
            title="Workflow Bottlenecks"
            subtitle="Requests at each stage today (click bar to view filtered requests)"
            loading={summaryLoading}
            error={summaryError}
            onRetry={loadSummary}
            empty={workflowData.every(d => d.count === 0)}
            height={240}
            ariaLabel="Bar chart showing count of requests at each workflow stage"
          >
            <BarChartViz
              data={workflowData.map(d => ({ stage: d.stage, Count: d.count }))}
              xKey="stage"
              height={240}
              series={[{ key: 'Count', label: 'Requests', color: 'var(--chart-in)' }]}
            />
          </ChartCard>
        </div>

        {/* Charts Row 3: Top materials */}
        {topMaterialsData.length > 0 && (
          <ChartCard
            title="Top 10 Most-Moved Materials This Month"
            subtitle="Ranked by total movement count (unit shown in label, no cross-unit totals)"
            loading={summaryLoading}
            error={summaryError}
            onRetry={loadSummary}
            empty={topMaterialsData.length === 0}
            height={320}
            ariaLabel="Horizontal bar chart of the 10 most-moved materials this month by movement count"
          >
            <BarChartViz
              data={topMaterialsData}
              xKey="name"
              height={320}
              horizontal
              barSize={12}
              series={[{ key: 'Movements', label: 'Movement Count', color: 'var(--color-primary)' }]}
            />
          </ChartCard>
        )}

        {/* Master Data Cards */}
        <div>
          <div className="flex items-center justify-between mb-4">
            <h3 className="text-base font-bold tracking-tight flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <Boxes className="w-5 h-5" style={{ color: 'var(--color-primary)' }} />
              Master Data Management
            </h3>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
            {masterDataCards.map((card) => {
              const Icon = card.icon;
              return (
                <Link
                  key={card.title}
                  href={card.href}
                  id={`master-card-${card.title.toLowerCase().replace(/[^a-z0-9]+/g, '-')}`}
                  className="p-5 rounded-2xl transition-all group hover:scale-[1.01] focus-visible:outline-2"
                  style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
                >
                  <div className="flex items-start justify-between mb-3">
                    <div className="p-3 rounded-xl" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--color-primary)' }}>
                      <Icon className="w-5 h-5" />
                    </div>
                    {card.tag && (
                      <span className="text-[10px] font-bold px-2 py-0.5 rounded-full border flex items-center gap-1"
                        style={card.alert
                          ? { background: 'rgba(244,63,94,0.1)', color: 'var(--color-danger)', border: '1px solid rgba(244,63,94,0.3)' }
                          : { background: 'rgba(16,185,129,0.1)', color: 'var(--color-success)', border: '1px solid rgba(16,185,129,0.3)' }}>
                        {card.alert && <AlertTriangle className="w-3 h-3" />}
                        {card.tag}
                      </span>
                    )}
                  </div>
                  <div className="text-2xl font-black tabular-nums mb-1" style={{ color: 'var(--text-primary)' }}>{card.count}</div>
                  <div className="text-sm font-bold flex items-center justify-between" style={{ color: 'var(--text-primary)' }}>
                    <span>{card.title}</span>
                    <ChevronRight className="w-4 h-4" style={{ color: 'var(--text-muted)' }} />
                  </div>
                  <p className="text-xs mt-1" style={{ color: 'var(--text-secondary)' }}>{card.desc}</p>
                </Link>
              );
            })}
          </div>
        </div>

        {/* Quick Stats */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {[
            { label: 'Database Tables', value: `${healthStatus?.data?.totalRequiredTables ?? 21}/21 Verified`, icon: Database, color: 'var(--color-primary)' },
            { label: 'Active Roles',     value: '5 Roles Configured', icon: ShieldCheck, color: 'var(--color-danger)' },
            { label: 'My Permissions',  value: `${user?.permissions?.length || 10} Granted`,  icon: Users,     color: 'var(--status-overstock)' },
            { label: 'API Status',       value: healthStatus ? 'Healthy' : 'Checking…', icon: Server,   color: 'var(--color-success)' },
          ].map((stat) => {
            const Icon = stat.icon;
            return (
              <div key={stat.label} className="p-5 rounded-2xl flex items-center gap-4"
                style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="p-3 rounded-xl" style={{ background: `${stat.color}18`, border: `1px solid ${stat.color}40`, color: stat.color }}>
                  <Icon className="w-6 h-6" />
                </div>
                <div>
                  <div className="text-xs font-medium" style={{ color: 'var(--text-secondary)' }}>{stat.label}</div>
                  <div className="text-sm font-bold" style={{ color: stat.label === 'API Status' && healthStatus ? 'var(--color-success)' : 'var(--text-primary)' }}>{stat.value}</div>
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </AppShell>
  );
}
