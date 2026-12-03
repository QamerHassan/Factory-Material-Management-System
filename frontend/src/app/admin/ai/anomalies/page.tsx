'use client';

import React, { useEffect, useState, useCallback, useMemo } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { aiApi } from '@/lib/aiApi';
import { AiAnomalyCheckResponse } from '@/types/ai';
import {
  AlertTriangle,
  ShieldAlert,
  ShieldCheck,
  RefreshCw,
  ArrowLeft,
  ArrowUpRight,
  ArrowDownLeft,
  Search,
  Info,
  Activity,
  ChevronDown,
  ChevronUp,
} from 'lucide-react';

export default function AnomaliesPage() {
  const [data, setData] = useState<AiAnomalyCheckResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [riskFilter, setRiskFilter] = useState<string>('ALL');
  const [search, setSearch] = useState<string>('');
  const [expandedMaterialIds, setExpandedMaterialIds] = useState<Record<string, boolean>>({});

  const loadAnomalies = useCallback(async () => {
    try {
      const res = await aiApi.getAnomalies();
      setData(res);
      // Auto-expand materials with anomalies
      const initialExpanded: Record<string, boolean> = {};
      (res.results || []).forEach((r) => {
        if (r.anomaliesDetected > 0) {
          initialExpanded[r.materialId] = true;
        }
      });
      setExpandedMaterialIds(initialExpanded);
    } catch (err) {
      console.error('Failed to load anomalies:', err);
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    loadAnomalies();
  }, [loadAnomalies]);

  const handleRefresh = () => {
    setRefreshing(true);
    loadAnomalies();
  };

  const toggleExpand = (matId: string) => {
    setExpandedMaterialIds((prev) => ({
      ...prev,
      [matId]: !prev[matId],
    }));
  };

  const results = data?.results || [];

  const highRiskCount = results.filter((r) => r.riskLevel === 'HIGH').length;
  const medRiskCount = results.filter((r) => r.riskLevel === 'MEDIUM').length;
  const totalAnomalies = results.reduce((acc, r) => acc + r.anomaliesDetected, 0);

  const filteredResults = useMemo(() => {
    return results.filter((r) => {
      if (riskFilter !== 'ALL' && r.riskLevel !== riskFilter) return false;
      if (search.trim()) {
        const query = search.toLowerCase();
        const matchesCode = r.materialCode.toLowerCase().includes(query);
        const matchesName = r.materialName.toLowerCase().includes(query);
        if (!matchesCode && !matchesName) return false;
      }
      return true;
    });
  }, [results, riskFilter, search]);

  const getRiskBadge = (risk: string) => {
    switch (risk) {
      case 'HIGH':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-bold" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}>
            <ShieldAlert className="w-3.5 h-3.5" /> HIGH RISK
          </span>
        );
      case 'MEDIUM':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-semibold" style={{ background: 'var(--color-warning-subtle)', color: 'var(--color-warning)', border: '1px solid var(--color-warning-border)' }}>
            <AlertTriangle className="w-3.5 h-3.5" /> MODERATE
          </span>
        );
      default:
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-medium" style={{ background: 'var(--color-success-subtle)', color: 'var(--color-success)', border: '1px solid var(--color-success-border)' }}>
            <ShieldCheck className="w-3.5 h-3.5" /> LOW RISK
          </span>
        );
    }
  };

  return (
    <AppShell allowedRoles={['ADMIN', 'MANAGER']}>
      <div className="space-y-6">
        {/* Breadcrumb */}
        <div className="flex items-center gap-2 text-sm" style={{ color: 'var(--text-secondary)' }}>
          <Link href="/admin/ai" className="hover:underline flex items-center gap-1 transition" style={{ color: 'var(--color-primary)' }}>
            <ArrowLeft className="w-4 h-4" /> AI Advisory
          </Link>
          <span>/</span>
          <span style={{ color: 'var(--text-primary)' }}>Anomaly Detection</span>
        </div>

        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 border-b pb-5" style={{ borderColor: 'var(--border-base)' }}>
          <div>
            <h1 className="text-2xl font-bold tracking-tight flex items-center gap-3" style={{ color: 'var(--text-primary)' }}>
              <AlertTriangle className="w-6 h-6 text-purple-500" />
              Volume Anomaly Detection
            </h1>
            <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
              Statistical outlier identification based on Z-score (&gt; 2.5) and IQR across 90-day transaction history.
            </p>
          </div>

          <button
            onClick={handleRefresh}
            disabled={refreshing}
            className="inline-flex items-center gap-2 px-3.5 py-2 text-sm font-medium rounded-lg transition"
            style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
          >
            <RefreshCw className={`w-4 h-4 ${refreshing ? 'animate-spin' : ''}`} />
            Scan Transactions
          </button>
        </div>

        {/* Advisory Banner */}
        <div className="p-4 rounded-xl text-xs flex items-start gap-3 shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <Info className="w-4 h-4 text-cyan-500 shrink-0 mt-0.5" />
          <div style={{ color: 'var(--text-secondary)' }}>
            <span className="font-semibold text-cyan-600 dark:text-cyan-300">Observation Rule: </span>
            Anomalies highlight transactions that deviate significantly from historical patterns. They serve as an audit hint for management review and do not reject or invalidate recorded transactions.
          </div>
        </div>

        {/* Metrics Bar */}
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-4">
          <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Materials Evaluated</div>
            <div className="text-2xl font-bold mt-1" style={{ color: 'var(--text-primary)' }}>
              {data?.materialsEvaluated ?? 0}
            </div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>90-Day Transaction Scope</div>
          </div>

          <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Total Outliers Flagged</div>
            <div className="text-2xl font-bold mt-1 text-purple-600 dark:text-purple-400">{totalAnomalies}</div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Z-Score &gt; 2.5 Dev</div>
          </div>

          <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium text-rose-500">High Risk Materials</div>
            <div className="text-2xl font-bold text-rose-500 mt-1">{highRiskCount}</div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Frequent Outliers</div>
          </div>

          <div className="p-4 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium text-amber-500">Moderate Risk</div>
            <div className="text-2xl font-bold text-amber-500 mt-1">{medRiskCount}</div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Isolated Spikes</div>
          </div>
        </div>

        {/* Filters */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 p-3 rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="relative flex-1 max-w-md">
            <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
            <input
              type="text"
              placeholder="Search material code or name..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="w-full pl-9 pr-4 py-1.5 text-sm rounded-lg focus:outline-none"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>

          <div className="flex items-center gap-2">
            <span className="text-xs" style={{ color: 'var(--text-secondary)' }}>Risk Level:</span>
            <div className="flex items-center gap-1 p-1 rounded-lg" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
              {['ALL', 'HIGH', 'MEDIUM', 'LOW'].map((risk) => (
                <button
                  key={risk}
                  onClick={() => setRiskFilter(risk)}
                  className="px-3 py-1 text-xs font-medium rounded-md transition"
                  style={
                    riskFilter === risk
                      ? { background: 'var(--bg-surface)', color: 'var(--text-primary)', fontWeight: 'bold', boxShadow: '0 1px 2px rgba(0,0,0,0.08)' }
                      : { color: 'var(--text-secondary)', background: 'transparent' }
                  }
                >
                  {risk}
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Material Anomaly Cards */}
        <div className="space-y-4">
          {filteredResults.map((mat) => {
            const isExpanded = !!expandedMaterialIds[mat.materialId];
            return (
              <div
                key={mat.materialId}
                className="rounded-2xl overflow-hidden shadow-sm"
                style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
              >
                {/* Header */}
                <div
                  onClick={() => toggleExpand(mat.materialId)}
                  className="p-5 flex flex-col md:flex-row md:items-center md:justify-between gap-4 cursor-pointer transition hover:opacity-90"
                >
                  <div className="flex items-start md:items-center gap-3">
                    <div className="p-2.5 rounded-xl text-purple-600 dark:text-purple-400" style={{ background: 'rgba(168, 85, 247, 0.1)', border: '1px solid rgba(168, 85, 247, 0.2)' }}>
                      <Activity className="w-5 h-5" />
                    </div>
                    <div>
                      <div className="flex items-center gap-2">
                        <span className="font-semibold text-base" style={{ color: 'var(--text-primary)' }}>
                          {mat.materialName}
                        </span>
                        <span className="font-mono text-xs px-2 py-0.5 rounded font-semibold text-cyan-600 dark:text-cyan-400" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
                          {mat.materialCode}
                        </span>
                      </div>
                      <div className="text-xs mt-1 flex items-center gap-3" style={{ color: 'var(--text-secondary)' }}>
                        <span>Mean: {Number(mat.meanQuantity ?? 0).toFixed(2)} {mat.unitAbbreviation}</span>
                        <span>&bull;</span>
                        <span>Std Dev (&sigma;): {Number(mat.stdQuantity ?? 0).toFixed(2)} {mat.unitAbbreviation}</span>
                        <span>&bull;</span>
                        <span>{mat.transactionCount ?? 0} transactions analyzed</span>
                      </div>
                    </div>
                  </div>

                  <div className="flex items-center gap-4">
                    <div className="text-right">
                      <div className="text-xs" style={{ color: 'var(--text-muted)' }}>Anomalies Detected</div>
                      <div className="font-bold text-sm" style={{ color: 'var(--text-primary)' }}>
                        {mat.anomaliesDetected > 0 ? (
                          <span className="font-semibold text-purple-600 dark:text-purple-400">
                            {mat.anomaliesDetected} Outlier{mat.anomaliesDetected !== 1 ? 's' : ''}
                          </span>
                        ) : (
                          <span className="font-normal" style={{ color: 'var(--text-muted)' }}>None (Clean)</span>
                        )}
                      </div>
                    </div>

                    <div>{getRiskBadge(mat.riskLevel)}</div>

                    <button className="p-1 transition" style={{ color: 'var(--text-secondary)' }}>
                      {isExpanded ? (
                        <ChevronUp className="w-5 h-5" />
                      ) : (
                        <ChevronDown className="w-5 h-5" />
                      )}
                    </button>
                  </div>
                </div>

                {/* Expanded Anomaly Details */}
                {isExpanded && (
                  <div className="p-5 border-t" style={{ background: 'var(--bg-elevated)', borderColor: 'var(--border-base)' }}>
                    {(mat.anomalies?.length ?? 0) > 0 ? (
                      <div className="space-y-3">
                        <div className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>
                          Specific Detected Outliers (Z &gt; 2.5)
                        </div>
                        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                          {mat.anomalies?.map((anom, idx) => (
                            <div
                              key={idx}
                              className="p-3.5 rounded-xl space-y-2 shadow-xs"
                              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
                            >
                              <div className="flex items-center justify-between">
                                <div className="flex items-center gap-2">
                                  {anom.transactionType === 'IN' ? (
                                    <span className="p-1 rounded" style={{ background: 'var(--color-success-subtle)', color: 'var(--color-success)' }}>
                                      <ArrowDownLeft className="w-3.5 h-3.5" />
                                    </span>
                                  ) : (
                                    <span className="p-1 rounded" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)' }}>
                                      <ArrowUpRight className="w-3.5 h-3.5" />
                                    </span>
                                  )}
                                  <span className="text-xs font-semibold" style={{ color: 'var(--text-primary)' }}>
                                    {anom.transactionType} Movement
                                  </span>
                                </div>
                                <span className="font-mono text-xs px-2 py-0.5 rounded font-bold" style={{ background: 'rgba(168, 85, 247, 0.1)', color: '#9333ea', border: '1px solid rgba(168, 85, 247, 0.25)' }}>
                                  z = {Number(anom.zScore ?? 0).toFixed(2)}
                                </span>
                              </div>

                              <div className="text-sm font-bold text-cyan-600 dark:text-cyan-400">
                                {Number(anom.quantity ?? 0).toFixed(2)} {mat.unitAbbreviation}
                              </div>

                              <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>{anom.explanation}</p>

                              <div className="text-[11px]" style={{ color: 'var(--text-muted)' }}>
                                Recorded: {new Date(anom.timestamp).toLocaleString()}
                              </div>
                            </div>
                          ))}
                        </div>
                      </div>
                    ) : (
                      <div className="text-center py-4 text-xs" style={{ color: 'var(--text-muted)' }}>
                        No transactions exceeded the 2.5 standard deviation threshold. Demand pattern is normal.
                      </div>
                    )}
                  </div>
                )}
              </div>
            );
          })}

          {filteredResults.length === 0 && (
            <div className="p-12 text-center rounded-2xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
              {loading ? 'Running statistical anomaly scans...' : 'No materials found matching criteria.'}
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="p-4 rounded-xl text-xs flex items-center justify-between shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
          <span>{data?.advisoryNote}</span>
          <span style={{ color: 'var(--text-muted)' }}>
            Last Evaluated: {data?.evaluatedAt ? new Date(data.evaluatedAt).toLocaleTimeString() : '-'}
          </span>
        </div>
      </div>
    </AppShell>
  );
}
