'use client';

import React, { useEffect, useState } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { useAuth } from '@/contexts/AuthContext';
import { checksApi } from '@/lib/checksApi';
import { CheckSummary } from '@/types/checks';
import { ChartCard } from '@/components/charts/ChartCard';
import { DonutChartViz, BarChartViz } from '@/components/charts/ChartPrimitives';
import {
  ClipboardCheck, CheckCircle2, XCircle, Clock, ArrowRight, Loader2, History, Warehouse,
} from 'lucide-react';
import { useRouter } from 'next/navigation';

export default function CheckerDashboardPage() {
  const { user } = useAuth();
  const router = useRouter();
  const [summary, setSummary] = useState<CheckSummary | null>(null);
  const [loadingSummary, setLoadingSummary] = useState(true);

  useEffect(() => {
    checksApi
      .getSummary()
      .then(setSummary)
      .catch(() => {})
      .finally(() => setLoadingSummary(false));
  }, []);

  // ── Chart data ─────────────────────────────────────────────────────────────

  const resultDonut = summary
    ? [
        { name: 'Accepted', value: summary.acceptedToday ?? 0, color: 'var(--color-success)' },
        { name: 'Rejected', value: summary.rejectedToday ?? 0, color: 'var(--color-danger)'  },
        { name: 'Pending',  value: summary.pendingNow ?? 0,    color: 'var(--chart-pending)' },
      ].filter(d => d.value > 0)
    : [];

  // Today's breakdown bar chart using real CheckSummary fields
  const todayBarData = summary
    ? [
        { status: 'Pending',  Count: summary.pendingNow    ?? 0 },
        { status: 'Accepted', Count: summary.acceptedToday ?? 0 },
        { status: 'Rejected', Count: summary.rejectedToday ?? 0 },
      ]
    : [];

  const kpis = [
    { label: 'Pending Now',     value: summary?.pendingNow ?? 0,    icon: ClipboardCheck, color: 'var(--chart-out)',     href: '/checker/pending' },
    { label: 'Accepted Today',  value: summary?.acceptedToday ?? 0, icon: CheckCircle2,   color: 'var(--color-success)', href: '/checker/history' },
    { label: 'Rejected Today',  value: summary?.rejectedToday ?? 0, icon: XCircle,        color: 'var(--color-danger)',  href: '/checker/history' },
    { label: 'Avg. Wait Time',  value: summary?.averageWaitingTime ?? '—', icon: Clock,   color: 'var(--color-primary)', href: undefined },
  ];

  return (
    <AppShell
      allowedRoles={['CHECKER', 'ADMIN']}
      pageTitle="Physical Inspection & Verification"
      pageSubtitle="Verify received items, count actual quantities, inspect condition"
    >
      <div className="space-y-6">
        {/* Welcome Banner */}
        <div className="p-6 sm:p-8 rounded-3xl" style={{ background: 'linear-gradient(135deg, var(--bg-surface) 0%, var(--bg-elevated) 100%)', border: '1px solid var(--border-base)' }}>
          <span className="text-xs font-bold uppercase tracking-wider px-3 py-1 rounded-full"
            style={{ background: 'rgba(245,158,11,0.1)', color: 'var(--status-low)', border: '1px solid rgba(245,158,11,0.2)' }}>
            Quality & Physical Inspector
          </span>
          <h2 className="mt-3 text-2xl sm:text-3xl font-extrabold" style={{ color: 'var(--text-primary)' }}>
            Welcome, {user?.fullName || user?.username}
          </h2>
          <p className="mt-2 text-sm max-w-2xl" style={{ color: 'var(--text-secondary)' }}>
            Inspect consignments before manager approval. Your verified counts safeguard inventory accuracy.
          </p>
          <Link href="/checker/pending"
            className="mt-5 inline-flex items-center gap-2 px-4 py-2 rounded-xl font-bold text-sm transition-all min-h-[44px]"
            style={{ background: 'var(--status-low)', color: '#020617' }}>
            <ClipboardCheck className="w-4 h-4" />
            Go to Inspection Queue
            <ArrowRight className="w-4 h-4" />
          </Link>
        </div>

        {/* KPI Cards */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
          {kpis.map(kpi => {
            const Icon = kpi.icon;
            const inner = (
              <div className="p-5 rounded-2xl transition-all hover:scale-[1.02] space-y-3"
                style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
                aria-label={`${kpi.label}: ${kpi.value}`}>
                <div className="w-9 h-9 rounded-xl border flex items-center justify-center"
                  style={{ background: `${kpi.color}20`, borderColor: `${kpi.color}40`, color: kpi.color }}>
                  <Icon className="w-4 h-4" />
                </div>
                <div>
                  <div className="text-2xl font-extrabold tabular-nums" style={{ color: kpi.color }}>
                    {loadingSummary ? <Loader2 className="w-5 h-5 animate-spin" style={{ color: 'var(--text-muted)' }} /> : kpi.value}
                  </div>
                  <div className="text-xs mt-0.5" style={{ color: 'var(--text-muted)' }}>{kpi.label}</div>
                </div>
              </div>
            );
            return kpi.href
              ? <Link key={kpi.label} href={kpi.href}>{inner}</Link>
              : <div key={kpi.label}>{inner}</div>;
          })}
        </div>

        {/* Charts */}
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <ChartCard
            title="Today's Check Results"
            subtitle="Accepted vs rejected vs still pending (click to filter)"
            loading={loadingSummary}
            empty={resultDonut.length === 0}
            emptyMessage="No check activity yet today."
            height={220}
            ariaLabel="Donut chart of today's inspection outcomes"
          >
            <DonutChartViz
              data={resultDonut}
              height={220}
              centerLabel="checks"
              centerValue={resultDonut.reduce((s, d) => s + d.value, 0)}
              onSliceClick={(s) => {
                if (s.name === 'Pending') router.push('/checker/pending');
                else router.push('/checker/history');
              }}
            />
          </ChartCard>

          <ChartCard
            title="Inspection Counts — Today"
            subtitle="Pending vs accepted vs rejected for all checks today"
            loading={loadingSummary}
            empty={todayBarData.every(d => d.Count === 0)}
            emptyMessage="No check activity yet today."
            height={220}
            ariaLabel="Bar chart of today's inspection outcomes by status"
          >
            <BarChartViz
              data={todayBarData}
              xKey="status"
              height={220}
              series={[
                { key: 'Count', label: 'Requests', color: 'var(--chart-pending)' },
              ]}
            />
          </ChartCard>
        </div>

        {/* Quick Access */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          {[
            { href: '/checker/pending', label: 'Pending Checks',  sub: 'Inspect submitted requests', icon: ClipboardCheck, color: 'var(--status-low)' },
            { href: '/checker/history', label: 'My Inspections',  sub: 'Review completed history',   icon: History,        color: 'var(--color-primary)' },
            { href: '/checker/stock',   label: 'Stock Levels',    sub: 'View current inventory',     icon: Warehouse,      color: 'var(--color-success)' },
          ].map(c => {
            const Icon = c.icon;
            return (
              <Link key={c.href} href={c.href}
                className="group p-5 rounded-2xl flex items-center gap-4 transition-all hover:scale-[1.01]"
                style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
                <div className="w-10 h-10 rounded-xl flex items-center justify-center shrink-0"
                  style={{ background: `${c.color}20`, border: `1px solid ${c.color}40`, color: c.color }}>
                  <Icon className="w-5 h-5" />
                </div>
                <div className="flex-1">
                  <div className="text-sm font-bold" style={{ color: 'var(--text-primary)' }}>{c.label}</div>
                  <div className="text-xs" style={{ color: 'var(--text-secondary)' }}>{c.sub}</div>
                </div>
                <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" style={{ color: 'var(--text-muted)' }} />
              </Link>
            );
          })}
        </div>
      </div>
    </AppShell>
  );
}
