'use client';

import React, { useEffect, useState, useCallback } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { aiApi } from '@/lib/aiApi';
import {
  AiServiceStatus,
  AiReorderSuggestionsResponse,
  AiAnomalyCheckResponse,
} from '@/types/ai';
import {
  Brain,
  TrendingUp,
  AlertTriangle,
  Package,
  Activity,
  AlertCircle,
  RefreshCw,
  ArrowRight,
  ShieldAlert,
  Sparkles,
  Info,
} from 'lucide-react';

export default function AiHubPage() {
  const [status, setStatus] = useState<AiServiceStatus | null>(null);
  const [suggestions, setSuggestions] = useState<AiReorderSuggestionsResponse | null>(null);
  const [anomalies, setAnomalies] = useState<AiAnomalyCheckResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);

  const loadData = useCallback(async () => {
    try {
      const [statusRes, suggRes, anomRes] = await Promise.allSettled([
        aiApi.getStatus(),
        aiApi.getReorderSuggestions(),
        aiApi.getAnomalies(),
      ]);

      if (statusRes.status === 'fulfilled') setStatus(statusRes.value);
      if (suggRes.status === 'fulfilled') setSuggestions(suggRes.value);
      if (anomRes.status === 'fulfilled') setAnomalies(anomRes.value);
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    loadData();
  }, [loadData]);

  const handleRefresh = () => {
    setRefreshing(true);
    loadData();
  };

  const isHealthy = status?.status === 'healthy';
  const criticalCount = suggestions?.suggestions?.filter((s) => s.priority === 'CRITICAL').length || 0;
  const highRiskAnomalies = anomalies?.results?.filter((r) => r.riskLevel === 'HIGH').length || 0;

  return (
    <AppShell allowedRoles={['ADMIN', 'MANAGER']}>
      <div className="space-y-6">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 border-b pb-5" style={{ borderColor: 'var(--border-base)' }}>
          <div className="space-y-1">
            <div className="flex items-center gap-3">
              <div className="p-2.5 rounded-xl text-cyan-500" style={{ background: 'rgba(6, 182, 212, 0.1)', border: '1px solid rgba(6, 182, 212, 0.2)' }}>
                <Brain className="w-6 h-6" />
              </div>
              <h1 className="text-2xl font-bold tracking-tight flex items-center gap-2" style={{ color: 'var(--text-primary)' }}>
                AI Advisory &amp; Forecasting
                <span className="text-xs px-2.5 py-0.5 rounded-full font-normal text-cyan-600 dark:text-cyan-300" style={{ background: 'rgba(6, 182, 212, 0.15)', border: '1px solid rgba(6, 182, 212, 0.3)' }}>
                  Phase 9
                </span>
              </h1>
            </div>
            <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>
              Statistical demand forecasting, pending-aware reorder suggestions, and volume anomaly detection.
            </p>
          </div>

          <div className="flex items-center gap-3">
            <button
              onClick={handleRefresh}
              disabled={refreshing}
              className="inline-flex items-center gap-2 px-3.5 py-2 text-sm font-medium rounded-lg transition"
              style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              <RefreshCw className={`w-4 h-4 ${refreshing ? 'animate-spin' : ''}`} />
              Refresh Insights
            </button>
          </div>
        </div>

        {/* Advisory Banner */}
        <div className="p-4 rounded-xl flex items-start gap-3 shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <Info className="w-5 h-5 text-cyan-500 shrink-0 mt-0.5" />
          <div className="text-sm">
            <span className="font-semibold text-cyan-600 dark:text-cyan-300">Non-negotiable Advisory Contract: </span>
            <span style={{ color: 'var(--text-secondary)' }}>
              AI models provide observational insights only. AI never writes to stock ledgers, never auto-approves requests, and never sums across incompatible units. Stock is updated strictly upon physical Gate pass confirmation.
            </span>
          </div>
        </div>

        {/* Service Status Bar */}
        <div className="grid grid-cols-1 md:grid-cols-4 gap-4">
          <div className="p-4 rounded-xl flex items-center justify-between" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="space-y-1">
              <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Service Status</div>
              <div className="flex items-center gap-2">
                <span className={`w-2.5 h-2.5 rounded-full ${isHealthy ? 'bg-emerald-500 animate-pulse' : 'bg-amber-500'}`} />
                <span className="text-base font-semibold capitalize" style={{ color: 'var(--text-primary)' }}>
                  {status?.status || (loading ? 'Connecting...' : 'Degraded')}
                </span>
              </div>
            </div>
            <Activity className={`w-5 h-5 ${isHealthy ? 'text-emerald-500' : 'text-amber-500'}`} />
          </div>

          <div className="p-4 rounded-xl flex items-center justify-between" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="space-y-1">
              <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Model Engine</div>
              <div className="text-base font-semibold" style={{ color: 'var(--text-primary)' }}>
                {status?.model || 'Scikit / Stats (Local)'}
              </div>
            </div>
            <Sparkles className="w-5 h-5 text-cyan-500" />
          </div>

          <div className="p-4 rounded-xl flex items-center justify-between" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="space-y-1">
              <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Critical Reorders</div>
              <div className="text-base font-bold text-rose-500">
                {criticalCount} Item{criticalCount !== 1 ? 's' : ''}
              </div>
            </div>
            <AlertCircle className="w-5 h-5 text-rose-500" />
          </div>

          <div className="p-4 rounded-xl flex items-center justify-between" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="space-y-1">
              <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>High Risk Anomalies</div>
              <div className="text-base font-bold text-amber-500">
                {highRiskAnomalies} Material{highRiskAnomalies !== 1 ? 's' : ''}
              </div>
            </div>
            <ShieldAlert className="w-5 h-5 text-amber-500" />
          </div>
        </div>

        {/* Feature Cards Grid */}
        <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
          {/* Card 1: Forecasting */}
          <div className="rounded-2xl p-6 flex flex-col justify-between transition hover:shadow-md" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="space-y-4">
              <div className="flex items-center justify-between">
                <div className="p-3 rounded-xl text-blue-500" style={{ background: 'rgba(59, 130, 246, 0.1)', border: '1px solid rgba(59, 130, 246, 0.2)' }}>
                  <TrendingUp className="w-6 h-6" />
                </div>
                <span className="text-xs font-medium px-2 py-1 rounded" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)' }}>
                  30-Day Forecast
                </span>
              </div>
              <div>
                <h3 className="text-lg font-semibold" style={{ color: 'var(--text-primary)' }}>Demand Forecasting</h3>
                <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
                  Predict material consumption trends with linear &amp; moving-average models and confidence intervals per unit.
                </p>
              </div>

              <div className="pt-2 text-xs space-y-1.5 border-t" style={{ borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
                <div className="flex justify-between">
                  <span>Consumption Trend Detection</span>
                  <span className="text-blue-500 font-medium">Active</span>
                </div>
                <div className="flex justify-between">
                  <span>Projected Stockout Calculation</span>
                  <span className="text-blue-500 font-medium">Per Material</span>
                </div>
              </div>
            </div>

            <Link
              href="/admin/ai/forecast"
              className="mt-6 inline-flex items-center justify-between w-full px-4 py-2.5 text-sm font-medium rounded-lg transition group"
              style={{ background: 'rgba(59, 130, 246, 0.1)', border: '1px solid rgba(59, 130, 246, 0.25)', color: 'var(--color-primary)' }}
            >
              <span>Explore Forecasts</span>
              <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" />
            </Link>
          </div>

          {/* Card 2: Reorder Suggestions */}
          <div className="rounded-2xl p-6 flex flex-col justify-between transition hover:shadow-md" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="space-y-4">
              <div className="flex items-center justify-between">
                <div className="p-3 rounded-xl text-amber-500" style={{ background: 'rgba(245, 158, 11, 0.1)', border: '1px solid rgba(245, 158, 11, 0.2)' }}>
                  <Package className="w-6 h-6" />
                </div>
                <span className="text-xs font-medium px-2 py-1 rounded" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)' }}>
                  Pending-Aware
                </span>
              </div>
              <div>
                <h3 className="text-lg font-semibold" style={{ color: 'var(--text-primary)' }}>Reorder Suggestions</h3>
                <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
                  Evaluates effective stock against min/max thresholds, accounting for pending IN and OUT movements.
                </p>
              </div>

              <div className="pt-2 text-xs space-y-1.5 border-t" style={{ borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
                <div className="flex justify-between">
                  <span>Materials Evaluated</span>
                  <span className="text-amber-500 font-medium">{suggestions?.totalMaterialsEvaluated ?? '-'}</span>
                </div>
                <div className="flex justify-between">
                  <span>Pending Move Deductions</span>
                  <span className="text-amber-500 font-medium">Included</span>
                </div>
              </div>
            </div>

            <Link
              href="/admin/ai/suggestions"
              className="mt-6 inline-flex items-center justify-between w-full px-4 py-2.5 text-sm font-medium rounded-lg transition group"
              style={{ background: 'rgba(245, 158, 11, 0.1)', border: '1px solid rgba(245, 158, 11, 0.25)', color: '#d97706' }}
            >
              <span>Review Suggestions</span>
              <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" />
            </Link>
          </div>

          {/* Card 3: Anomaly Detection */}
          <div className="rounded-2xl p-6 flex flex-col justify-between transition hover:shadow-md" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="space-y-4">
              <div className="flex items-center justify-between">
                <div className="p-3 rounded-xl text-purple-500" style={{ background: 'rgba(168, 85, 247, 0.1)', border: '1px solid rgba(168, 85, 247, 0.2)' }}>
                  <AlertTriangle className="w-6 h-6" />
                </div>
                <span className="text-xs font-medium px-2 py-1 rounded" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)' }}>
                  Z-Score &gt; 2.5
                </span>
              </div>
              <div>
                <h3 className="text-lg font-semibold" style={{ color: 'var(--text-primary)' }}>Anomaly Detection</h3>
                <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
                  Surfaces unusual spike transactions, outlier order volumes, and unexpected consumption shifts per material.
                </p>
              </div>

              <div className="pt-2 text-xs space-y-1.5 border-t" style={{ borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
                <div className="flex justify-between">
                  <span>Statistical Method</span>
                  <span className="text-purple-500 font-medium">Z-Score &amp; IQR</span>
                </div>
                <div className="flex justify-between">
                  <span>Materials Monitored</span>
                  <span className="text-purple-500 font-medium">{anomalies?.materialsEvaluated ?? '-'}</span>
                </div>
              </div>
            </div>

            <Link
              href="/admin/ai/anomalies"
              className="mt-6 inline-flex items-center justify-between w-full px-4 py-2.5 text-sm font-medium rounded-lg transition group"
              style={{ background: 'rgba(168, 85, 247, 0.1)', border: '1px solid rgba(168, 85, 247, 0.25)', color: '#9333ea' }}
            >
              <span>View Anomalies</span>
              <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" />
            </Link>
          </div>
        </div>
      </div>
    </AppShell>
  );
}
