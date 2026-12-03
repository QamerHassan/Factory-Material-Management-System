'use client';

import React, { useEffect, useState, useCallback, useMemo } from 'react';
import Link from 'next/link';
import { AppShell } from '@/components/layout/AppShell';
import { aiApi } from '@/lib/aiApi';
import { inventoryApi } from '@/lib/inventoryApi';
import { AiForecastResponse } from '@/types/ai';
import { StockItem } from '@/types/inventory';
import {
  TrendingUp,
  TrendingDown,
  Minus,
  RefreshCw,
  ArrowLeft,
  Box,
  Info,
} from 'lucide-react';

export default function ForecastPage() {
  const [materials, setMaterials] = useState<StockItem[]>([]);
  const [selectedMaterialId, setSelectedMaterialId] = useState<string>('');
  const [forecastDays, setForecastDays] = useState<number>(30);
  const [forecast, setForecast] = useState<AiForecastResponse | null>(null);
  const [loadingMaterials, setLoadingMaterials] = useState(true);
  const [loadingForecast, setLoadingForecast] = useState(false);
  const [hoverIndex, setHoverIndex] = useState<number | null>(null);

  // Load materials list
  useEffect(() => {
    async function fetchMaterials() {
      try {
        const res = await inventoryApi.getStockList({ pageSize: 100 });
        const list = res.items || [];
        setMaterials(list);
        if (list.length > 0) {
          setSelectedMaterialId(list[0].materialId);
        }
      } catch (err) {
        console.error('Failed to load materials:', err);
      } finally {
        setLoadingMaterials(false);
      }
    }
    fetchMaterials();
  }, []);

  // Load forecast whenever material or days change
  const fetchForecast = useCallback(async (matId: string, days: number) => {
    if (!matId) return;
    setLoadingForecast(true);
    try {
      const data = await aiApi.getForecast(matId, days);
      setForecast(data);
    } catch (err) {
      console.error('Failed to fetch forecast:', err);
    } finally {
      setLoadingForecast(false);
    }
  }, []);

  useEffect(() => {
    if (selectedMaterialId) {
      fetchForecast(selectedMaterialId, forecastDays);
    }
  }, [selectedMaterialId, forecastDays, fetchForecast]);

  const selectedMaterial = useMemo(
    () => materials.find((m) => m.materialId === selectedMaterialId),
    [materials, selectedMaterialId]
  );

  // SVG Chart Computations
  const chartData = useMemo(() => {
    if (!forecast || !forecast.forecastPoints || forecast.forecastPoints.length === 0) {
      return null;
    }
    const points = forecast.forecastPoints;
    const maxVal = Math.max(
      ...points.map((p) => Math.max(p.upperConfidence, p.predictedDemand)),
      1
    );
    const minVal = 0;
    const range = maxVal - minVal || 1;

    const width = 800;
    const height = 260;
    const padX = 40;
    const padY = 30;
    const chartW = width - padX * 2;
    const chartH = height - padY * 2;

    const coords = points.map((p, i) => {
      const x = padX + (i / (points.length - 1 || 1)) * chartW;
      const yPred = padY + chartH - ((p.predictedDemand - minVal) / range) * chartH;
      const yUpper = padY + chartH - ((p.upperConfidence - minVal) / range) * chartH;
      const yLower = padY + chartH - ((p.lowerConfidence - minVal) / range) * chartH;
      return { x, yPred, yUpper, yLower, ...p };
    });

    // Create SVG paths
    const predPath = coords.map((c, i) => `${i === 0 ? 'M' : 'L'} ${c.x} ${c.yPred}`).join(' ');

    // Confidence band area: forward along upper, backward along lower
    const upperPoints = coords.map((c, i) => `${i === 0 ? 'M' : 'L'} ${c.x} ${c.yUpper}`).join(' ');
    const lowerPointsReversed = [...coords]
      .reverse()
      .map((c) => `L ${c.x} ${c.yLower}`)
      .join(' ');
    const bandPath = `${upperPoints} ${lowerPointsReversed} Z`;

    return {
      width,
      height,
      coords,
      predPath,
      bandPath,
      maxVal,
      minVal,
    };
  }, [forecast]);

  const getTrendBadge = (trend?: string) => {
    switch (trend) {
      case 'increasing':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-semibold" style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}>
            <TrendingUp className="w-3.5 h-3.5" /> Increasing Demand
          </span>
        );
      case 'decreasing':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-semibold" style={{ background: 'var(--color-success-subtle)', color: 'var(--color-success)', border: '1px solid var(--color-success-border)' }}>
            <TrendingDown className="w-3.5 h-3.5" /> Decreasing Demand
          </span>
        );
      default:
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-semibold" style={{ background: 'rgba(59, 130, 246, 0.1)', color: 'var(--color-primary)', border: '1px solid rgba(59, 130, 246, 0.25)' }}>
            <Minus className="w-3.5 h-3.5" /> Stable Demand
          </span>
        );
    }
  };

  return (
    <AppShell allowedRoles={['ADMIN', 'MANAGER']}>
      <div className="space-y-6">
        {/* Breadcrumb & Navigation */}
        <div className="flex items-center gap-2 text-sm" style={{ color: 'var(--text-secondary)' }}>
          <Link href="/admin/ai" className="hover:underline flex items-center gap-1 transition" style={{ color: 'var(--color-primary)' }}>
            <ArrowLeft className="w-4 h-4" /> AI Advisory
          </Link>
          <span>/</span>
          <span style={{ color: 'var(--text-primary)' }}>Demand Forecasting</span>
        </div>

        {/* Header and Controls */}
        <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4 border-b pb-5" style={{ borderColor: 'var(--border-base)' }}>
          <div>
            <h1 className="text-2xl font-bold tracking-tight flex items-center gap-3" style={{ color: 'var(--text-primary)' }}>
              <TrendingUp className="w-6 h-6 text-blue-500" />
              Material Demand Forecasting
            </h1>
            <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
              Projected consumption curves and stockout estimates computed per material (single unit isolated).
            </p>
          </div>

          {/* Selectors */}
          <div className="flex flex-wrap items-center gap-3">
            {/* Material Selector */}
            <div className="flex items-center gap-2 rounded-lg px-3 py-1.5" style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)' }}>
              <Box className="w-4 h-4" style={{ color: 'var(--text-muted)' }} />
              <select
                value={selectedMaterialId}
                onChange={(e) => setSelectedMaterialId(e.target.value)}
                disabled={loadingMaterials}
                className="bg-transparent text-sm focus:outline-none cursor-pointer"
                style={{ color: 'var(--input-text)' }}
              >
                {materials.map((m) => (
                  <option key={m.materialId} value={m.materialId} style={{ background: 'var(--bg-surface)', color: 'var(--text-primary)' }}>
                    {m.materialCode} - {m.materialName} ({m.unitAbbreviation})
                  </option>
                ))}
              </select>
            </div>

            {/* Horizon Selector */}
            <div className="flex items-center gap-1 rounded-lg p-1" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              {[7, 14, 30, 60, 90].map((days) => (
                <button
                  key={days}
                  onClick={() => setForecastDays(days)}
                  className="px-3 py-1 text-xs font-medium rounded-md transition"
                  style={
                    forecastDays === days
                      ? { background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }
                      : { color: 'var(--text-secondary)', background: 'transparent' }
                  }
                >
                  {days}d
                </button>
              ))}
            </div>

            <button
              onClick={() => fetchForecast(selectedMaterialId, forecastDays)}
              disabled={loadingForecast}
              className="p-2 rounded-lg transition"
              style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
              title="Refresh Forecast"
            >
              <RefreshCw className={`w-4 h-4 ${loadingForecast ? 'animate-spin' : ''}`} />
            </button>
          </div>
        </div>

        {/* Metrics Grid */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <div className="p-4 rounded-xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Current Stock</div>
            <div className="text-2xl font-bold mt-1" style={{ color: 'var(--text-primary)' }}>
              {forecast?.currentStock ?? selectedMaterial?.quantityOnHand ?? 0}{' '}
              <span className="text-sm font-normal" style={{ color: 'var(--text-secondary)' }}>
                {forecast?.unitAbbreviation || selectedMaterial?.unitAbbreviation}
              </span>
            </div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>Live from Inventory Ledger</div>
          </div>

          <div className="p-4 rounded-xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Avg Daily Consumption</div>
            <div className="text-2xl font-bold mt-1 text-cyan-500">
              {forecast?.avgDailyConsumption?.toFixed(2) ?? '0.00'}{' '}
              <span className="text-sm font-normal" style={{ color: 'var(--text-secondary)' }}>
                {forecast?.unitAbbreviation}/day
              </span>
            </div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>
              Based on past {forecast?.historicalDaysUsed ?? 30} days
            </div>
          </div>

          <div className="p-4 rounded-xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Demand Trend</div>
            <div className="mt-2">{getTrendBadge(forecast?.trend)}</div>
            <div className="text-xs mt-2" style={{ color: 'var(--text-muted)' }}>
              Model: {forecast?.method || 'Linear Regression'}
            </div>
          </div>

          <div className="p-4 rounded-xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
            <div className="text-xs font-medium" style={{ color: 'var(--text-muted)' }}>Projected Stockout</div>
            <div className="mt-1">
              {forecast?.projectedStockoutDays != null ? (
                <div className="text-2xl font-bold text-rose-500">
                  ~{forecast.projectedStockoutDays}{' '}
                  <span className="text-sm font-normal" style={{ color: 'var(--text-secondary)' }}>Days Remaining</span>
                </div>
              ) : (
                <div className="text-lg font-semibold text-emerald-500 mt-1">
                  Safe / No Stockout
                </div>
              )}
            </div>
            <div className="text-xs mt-1" style={{ color: 'var(--text-muted)' }}>
              Confidence: {Math.round((forecast?.confidenceScore ?? 0.85) * 100)}%
            </div>
          </div>
        </div>

        {/* Chart Card */}
        <div className="p-6 rounded-2xl space-y-4 shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
            <div>
              <h2 className="text-base font-semibold" style={{ color: 'var(--text-primary)' }}>
                Demand Projection Curve ({forecastDays} Days)
              </h2>
              <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>
                Solid blue line = predicted demand; shaded area = 95% confidence interval.
              </p>
            </div>
            {hoverIndex !== null && chartData && chartData.coords[hoverIndex] && (
              <div className="px-3 py-1.5 rounded-lg text-xs" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}>
                <span className="font-semibold text-blue-500">
                  {chartData.coords[hoverIndex].date}:
                </span>{' '}
                {chartData.coords[hoverIndex].predictedDemand.toFixed(2)}{' '}
                {forecast?.unitAbbreviation} (Range: [
                {chartData.coords[hoverIndex].lowerConfidence.toFixed(2)} -{' '}
                {chartData.coords[hoverIndex].upperConfidence.toFixed(2)}])
              </div>
            )}
          </div>

          {/* SVG Canvas */}
          <div className="w-full overflow-x-auto">
            {chartData ? (
              <svg
                viewBox={`0 0 ${chartData.width} ${chartData.height}`}
                className="w-full h-64 select-none"
              >
                <defs>
                  <linearGradient id="bandGradient" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stopColor="#3b82f6" stopOpacity="0.25" />
                    <stop offset="100%" stopColor="#3b82f6" stopOpacity="0.05" />
                  </linearGradient>
                </defs>

                {/* Grid Lines */}
                {[0.25, 0.5, 0.75, 1.0].map((frac) => {
                  const y = 30 + 200 * (1 - frac);
                  const val = (chartData.maxVal * frac).toFixed(1);
                  return (
                    <g key={frac}>
                      <line
                        x1="40"
                        y1={y}
                        x2={chartData.width - 40}
                        y2={y}
                        stroke="currentColor"
                        strokeOpacity="0.15"
                        strokeDasharray="4 4"
                      />
                      <text x="35" y={y + 3} fill="currentColor" opacity="0.6" fontSize="10" textAnchor="end">
                        {val}
                      </text>
                    </g>
                  );
                })}

                {/* Confidence Band */}
                <path d={chartData.bandPath} fill="url(#bandGradient)" />

                {/* Prediction Line */}
                <path
                  d={chartData.predPath}
                  fill="none"
                  stroke="#38bdf8"
                  strokeWidth="2.5"
                  strokeLinecap="round"
                />

                {/* Data Points */}
                {chartData.coords.map((c, i) => (
                  <circle
                    key={i}
                    cx={c.x}
                    cy={c.yPred}
                    r={hoverIndex === i ? 5 : 2.5}
                    fill={hoverIndex === i ? '#ffffff' : '#38bdf8'}
                    stroke="#0284c7"
                    strokeWidth="1.5"
                    className="cursor-pointer transition-all"
                    onMouseEnter={() => setHoverIndex(i)}
                    onMouseLeave={() => setHoverIndex(null)}
                  />
                ))}
              </svg>
            ) : (
              <div className="h-64 flex items-center justify-center text-sm" style={{ color: 'var(--text-muted)' }}>
                {loadingForecast ? 'Generating statistical forecast...' : 'No historical data available for this material.'}
              </div>
            )}
          </div>
        </div>

        {/* Detailed Points Table */}
        <div className="rounded-2xl overflow-hidden shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
          <div className="p-4 border-b flex items-center justify-between" style={{ borderColor: 'var(--border-base)' }}>
            <h3 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Daily Projected Data Points</h3>
            <span className="text-xs" style={{ color: 'var(--text-secondary)' }}>
              Unit: <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{forecast?.unitAbbreviation || 'N/A'}</span>
            </span>
          </div>

          <div className="overflow-x-auto max-h-72">
            <table className="w-full text-left text-sm">
              <thead className="text-xs uppercase sticky top-0" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderBottom: '1px solid var(--border-base)' }}>
                <tr>
                  <th className="px-4 py-3">Projection Date</th>
                  <th className="px-4 py-3">Predicted Demand</th>
                  <th className="px-4 py-3">Lower Bound (95%)</th>
                  <th className="px-4 py-3">Upper Bound (95%)</th>
                </tr>
              </thead>
              <tbody className="divide-y" style={{ borderColor: 'var(--border-base)' }}>
                {forecast?.forecastPoints?.map((pt, idx) => (
                  <tr key={idx} className="transition" style={{ color: 'var(--text-secondary)' }}>
                    <td className="px-4 py-2.5 font-medium" style={{ color: 'var(--text-primary)' }}>{pt.date}</td>
                    <td className="px-4 py-2.5 font-semibold text-cyan-600 dark:text-cyan-400">
                      {Number(pt.predictedDemand ?? 0).toFixed(2)} {forecast?.unitAbbreviation || ''}
                    </td>
                    <td className="px-4 py-2.5" style={{ color: 'var(--text-secondary)' }}>
                      {Number(pt.lowerConfidence ?? 0).toFixed(2)} {forecast?.unitAbbreviation || ''}
                    </td>
                    <td className="px-4 py-2.5" style={{ color: 'var(--text-secondary)' }}>
                      {Number(pt.upperConfidence ?? 0).toFixed(2)} {forecast?.unitAbbreviation || ''}
                    </td>
                  </tr>
                ))}
                {(!forecast?.forecastPoints || forecast.forecastPoints.length === 0) && (
                  <tr>
                    <td colSpan={4} className="px-4 py-8 text-center" style={{ color: 'var(--text-muted)' }}>
                      No forecast data available.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>

        {/* Advisory Footer */}
        <div className="p-4 rounded-xl text-xs flex items-center justify-between" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}>
          <div className="flex items-center gap-2">
            <Info className="w-4 h-4 text-cyan-500" />
            <span>{forecast?.advisoryNote || 'AI projections are advisory and do not automatically initiate purchase orders or affect inventory ledgers.'}</span>
          </div>
          <span style={{ color: 'var(--text-muted)' }}>Method: {forecast?.method}</span>
        </div>
      </div>
    </AppShell>
  );
}
