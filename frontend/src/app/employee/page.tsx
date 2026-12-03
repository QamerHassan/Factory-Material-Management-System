'use client';

import React, { useEffect, useState } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { useAuth } from '@/contexts/AuthContext';
import { requestsApi } from '@/lib/requestsApi';
import { RequestSummary } from '@/types/requests';
import { ChartCard } from '@/components/charts/ChartCard';
import { DonutChartViz } from '@/components/charts/ChartPrimitives';
import {
  ArrowDownToLine, ArrowUpFromLine, Clock, CheckCircle2, XCircle,
  Package, AlertTriangle, LayoutDashboard, RefreshCw,
} from 'lucide-react';
import { useRouter } from 'next/navigation';

export default function EmployeeDashboardPage() {
  const { user } = useAuth();
  const router = useRouter();
  const [summary, setSummary] = useState<RequestSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const fetchSummary = async () => {
    try {
      setLoading(true);
      setError(null);
      const data = await requestsApi.getSummary();
      setSummary(data);
    } catch {
      setError('Could not load summary. Is the backend running?');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { fetchSummary(); }, []);

  // Chart data
  const statusDonut = summary
    ? [
        { name: 'Draft',       value: summary.draft,            color: 'var(--text-muted)'      },
        { name: 'In Check',    value: summary.pendingCheck,     color: 'var(--chart-pending)'   },
        { name: 'In Approval', value: summary.pendingApproval,  color: 'var(--status-low)'      },
        { name: 'Ready',       value: summary.readyForGate,     color: 'var(--chart-in)'        },
        { name: 'Completed',   value: summary.completed,        color: 'var(--color-success)'   },
        { name: 'Rejected',    value: (summary.cancelled ?? 0) + (summary.rejectedCheck ?? 0) + (summary.rejectedApproval ?? 0),
                                                                 color: 'var(--color-danger)'   },
      ].filter(d => d.value > 0)
    : [];

  const kpis = [
    { label: 'Draft',        value: summary?.draft ?? 0,          icon: Package,     color: 'var(--text-muted)',    href: '/employee/requests?status=DRAFT' },
    { label: 'In Check',     value: summary?.pendingCheck ?? 0,   icon: Clock,       color: 'var(--chart-pending)', href: '/employee/requests?status=PENDING_CHECK' },
    { label: 'In Approval',  value: summary?.pendingApproval ?? 0,icon: Clock,       color: 'var(--status-low)',    href: '/employee/requests?status=PENDING_APPROVAL' },
    { label: 'Ready',        value: summary?.readyForGate ?? 0,   icon: CheckCircle2,color: 'var(--chart-in)',      href: '/employee/requests?status=READY_FOR_GATE' },
    { label: 'Completed',    value: summary?.completed ?? 0,      icon: CheckCircle2,color: 'var(--color-success)', href: '/employee/requests?status=COMPLETED' },
    { label: 'Cancelled',    value: (summary?.cancelled ?? 0) + (summary?.rejectedCheck ?? 0) + (summary?.rejectedApproval ?? 0),
                                                                   icon: XCircle,    color: 'var(--color-danger)',  href: '/employee/requests' },
  ];

  return (
    <AppShell allowedRoles={['EMPLOYEE', 'ADMIN']} pageTitle="Requester Portal" pageSubtitle="Create and track your material IN/OUT requests">
      <div className="space-y-6">
        {/* Welcome Banner */}
        <div className="p-6 sm:p-8 rounded-3xl" style={{ background: 'linear-gradient(135deg, var(--bg-surface) 0%, var(--bg-elevated) 100%)', border: '1px solid var(--border-base)' }}>
          <span className="text-xs font-bold uppercase tracking-wider px-3 py-1 rounded-full"
            style={{ background: 'rgba(6,182,212,0.1)', color: 'var(--color-primary)', border: '1px solid rgba(6,182,212,0.2)' }}>
            Requester Workspace
          </span>
          <h2 className="mt-3 text-2xl sm:text-3xl font-extrabold" style={{ color: 'var(--text-primary)' }}>
            Welcome back, {user?.fullName || user?.username} 👋
          </h2>
          <p className="mt-2 text-sm max-w-2xl" style={{ color: 'var(--text-secondary)' }}>
            Initiate incoming raw material receipts or outgoing production dispatches. Every request is tracked end-to-end.
          </p>
        </div>

        {/* Quick Actions */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <Link href="/employee/requests/new?type=IN" id="new-in-request-btn"
            className="group p-6 rounded-2xl flex gap-4 items-start transition-all hover:scale-[1.01]"
            style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="w-12 h-12 rounded-xl flex items-center justify-center flex-shrink-0 transition-all"
              style={{ background: 'rgba(6,182,212,0.1)', border: '1px solid rgba(6,182,212,0.2)', color: 'var(--color-primary)' }}>
              <ArrowDownToLine className="w-6 h-6" />
            </div>
            <div>
              <h3 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>New Material IN</h3>
              <p className="text-xs mt-1" style={{ color: 'var(--text-secondary)' }}>Log incoming deliveries, supplier consignments, or returns.</p>
              <span className="mt-3 inline-flex text-xs font-semibold" style={{ color: 'var(--color-primary)' }}>Create IN Request →</span>
            </div>
          </Link>

          <Link href="/employee/requests/new?type=OUT" id="new-out-request-btn"
            className="group p-6 rounded-2xl flex gap-4 items-start transition-all hover:scale-[1.01]"
            style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="w-12 h-12 rounded-xl flex items-center justify-center flex-shrink-0"
              style={{ background: 'rgba(245,158,11,0.1)', border: '1px solid rgba(245,158,11,0.2)', color: 'var(--status-low)' }}>
              <ArrowUpFromLine className="w-6 h-6" />
            </div>
            <div>
              <h3 className="text-base font-bold" style={{ color: 'var(--text-primary)' }}>New Material OUT</h3>
              <p className="text-xs mt-1" style={{ color: 'var(--text-secondary)' }}>Request materials for production lines or department dispatch.</p>
              <span className="mt-3 inline-flex text-xs font-semibold" style={{ color: 'var(--status-low)' }}>Create OUT Request →</span>
            </div>
          </Link>
        </div>

        {/* KPI Cards */}
        <div>
          <div className="flex items-center justify-between mb-3">
            <h3 className="text-sm font-bold flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
              <LayoutDashboard className="w-4 h-4" style={{ color: 'var(--color-primary)' }} />
              My Request Overview
            </h3>
            <button onClick={fetchSummary} className="flex items-center gap-1.5 text-xs transition-colors" style={{ color: 'var(--text-secondary)' }}>
              <RefreshCw className={`w-3 h-3 ${loading ? 'animate-spin' : ''}`} />
              Refresh
            </button>
          </div>

          {error ? (
            <div className="p-4 rounded-xl flex items-center gap-2 text-xs"
              style={{ background: 'rgba(245,158,11,0.1)', border: '1px solid rgba(245,158,11,0.2)', color: 'var(--status-low)' }}>
              <AlertTriangle className="w-4 h-4 flex-shrink-0" />
              {error}
            </div>
          ) : loading ? (
            <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-3">
              {[...Array(6)].map((_, i) => (
                <div key={i} className="h-20 rounded-2xl animate-pulse" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }} />
              ))}
            </div>
          ) : (
            <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-3">
              {kpis.map(kpi => {
                const Icon = kpi.icon;
                return (
                  <Link key={kpi.label} href={kpi.href}
                    className="p-4 rounded-2xl flex flex-col gap-2 transition-all hover:scale-[1.02]"
                    style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
                    aria-label={`${kpi.label}: ${kpi.value}`}>
                    <Icon className="w-4 h-4" style={{ color: kpi.color }} />
                    <div className="text-2xl font-black tabular-nums" style={{ color: 'var(--text-primary)' }}>{kpi.value}</div>
                    <div className="text-[10px] font-medium" style={{ color: 'var(--text-muted)' }}>{kpi.label}</div>
                  </Link>
                );
              })}
            </div>
          )}
        </div>

        {/* Status Chart */}
        {summary && (
          <ChartCard
            title="My Requests by Status"
            subtitle="Distribution of all your requests (click a slice to filter)"
            loading={loading}
            empty={statusDonut.length === 0}
            emptyMessage="No requests submitted yet. Create your first request above."
            height={240}
            ariaLabel="Donut chart showing your requests by workflow status"
          >
            <DonutChartViz
              data={statusDonut}
              height={240}
              centerLabel="total"
              centerValue={statusDonut.reduce((s, d) => s + d.value, 0)}
              onSliceClick={(s) => {
                const m: Record<string, string> = {
                  'Draft': '/employee/requests?status=DRAFT',
                  'In Check': '/employee/requests?status=PENDING_CHECK',
                  'In Approval': '/employee/requests?status=PENDING_APPROVAL',
                  'Ready': '/employee/requests?status=READY_FOR_GATE',
                  'Completed': '/employee/requests?status=COMPLETED',
                  'Rejected': '/employee/requests',
                };
                if (m[s.name]) router.push(m[s.name]);
              }}
            />
          </ChartCard>
        )}

        {/* View All */}
        <div className="p-4 rounded-2xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <Link href="/employee/requests"
            className="flex items-center justify-between text-sm font-semibold transition-colors"
            style={{ color: 'var(--text-primary)' }}>
            <span className="flex items-center gap-2">
              <ArrowDownToLine className="w-4 h-4" style={{ color: 'var(--color-primary)' }} />
              View All My Requests
            </span>
            <span style={{ color: 'var(--text-muted)' }}>→</span>
          </Link>
        </div>
      </div>
    </AppShell>
  );
}
