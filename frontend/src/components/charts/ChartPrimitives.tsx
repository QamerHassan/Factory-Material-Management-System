'use client';

/**
 * Recharts chart building blocks — all themed via CSS variables.
 * Use these inside ChartCard. All charts are lazy-friendly (client-only).
 */
import React from 'react';
import {
  ResponsiveContainer,
  BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, Legend, Cell,
  LineChart, Line,
  PieChart, Pie,
} from 'recharts';

// ── Shared Tooltip ────────────────────────────────────────────────────────────

interface TooltipEntry {
  color?: string;
  name?: string | number;
  value?: string | number;
}

function ThemedTooltip({ active, payload, label }: { active?: boolean; payload?: TooltipEntry[]; label?: string }) {
  if (!active || !payload?.length) return null;
  return (
    <div
      className="rounded-xl border px-3 py-2 text-xs shadow-xl"
      style={{
        background: 'var(--chart-tooltip-bg)',
        borderColor: 'var(--chart-tooltip-border)',
        color: 'var(--text-primary)',
      }}
    >
      {label && <p className="font-semibold mb-1" style={{ color: 'var(--text-secondary)' }}>{label}</p>}
      {payload.map((entry: TooltipEntry, i: number) => (
        <div key={i} className="flex items-center gap-1.5">
          <span
            className="inline-block w-2 h-2 rounded-full flex-shrink-0"
            style={{ background: entry.color }}
          />
          <span style={{ color: 'var(--text-secondary)' }}>{entry.name}:</span>
          <span className="font-bold" style={{ color: 'var(--text-primary)' }}>
            {typeof entry.value === 'number'
              ? entry.value.toLocaleString(undefined, { maximumFractionDigits: 3 })
              : entry.value}
          </span>
        </div>
      ))}
    </div>
  );
}

// Shared axis/grid props
const axisProps = {
  tick: { fontSize: 10, fill: 'var(--chart-axis-text)' },
  axisLine: { stroke: 'var(--chart-grid)' },
  tickLine: false as const,
};

const gridProps = {
  strokeDasharray: '3 3',
  stroke: 'var(--chart-grid)',
};

// ── Bar Chart ─────────────────────────────────────────────────────────────────

export interface BarSeries {
  key: string;
  label: string;
  color: string;
  stackId?: string;
}

interface BarChartCardProps {
  data: Record<string, unknown>[];
  xKey: string;
  series: BarSeries[];
  height?: number;
  horizontal?: boolean;
  barSize?: number;
}

export function BarChartViz({
  data,
  xKey,
  series,
  height = 220,
  horizontal = false,
  barSize = 14,
}: BarChartCardProps) {
  if (horizontal) {
    return (
      <ResponsiveContainer width="100%" height={height}>
        <BarChart data={data} layout="vertical" margin={{ left: 0, right: 12, top: 4, bottom: 4 }}>
          <CartesianGrid {...gridProps} horizontal={false} />
          <XAxis type="number" {...axisProps} />
          <YAxis type="category" dataKey={xKey} {...axisProps} width={110} tick={{ fontSize: 10, fill: 'var(--chart-axis-text)' }} />
          <Tooltip content={<ThemedTooltip />} />
          {series.map((s) => (
            <Bar key={s.key} dataKey={s.key} name={s.label} fill={s.color} radius={[0, 4, 4, 0]} barSize={barSize} stackId={s.stackId} />
          ))}
          {series.length > 1 && <Legend wrapperStyle={{ fontSize: 10, color: 'var(--text-secondary)' }} />}
        </BarChart>
      </ResponsiveContainer>
    );
  }
  return (
    <ResponsiveContainer width="100%" height={height}>
      <BarChart data={data} margin={{ left: -8, right: 4, top: 4, bottom: 4 }}>
        <CartesianGrid {...gridProps} vertical={false} />
        <XAxis dataKey={xKey} {...axisProps} />
        <YAxis {...axisProps} />
        <Tooltip content={<ThemedTooltip />} />
        {series.map((s) => (
          <Bar key={s.key} dataKey={s.key} name={s.label} fill={s.color} radius={[4, 4, 0, 0]} barSize={barSize} stackId={s.stackId} />
        ))}
        {series.length > 1 && <Legend wrapperStyle={{ fontSize: 10, color: 'var(--text-secondary)' }} />}
      </BarChart>
    </ResponsiveContainer>
  );
}

// ── Line Chart ────────────────────────────────────────────────────────────────

export interface LineSeries {
  key: string;
  label: string;
  color: string;
  strokeDasharray?: string;
  dot?: boolean;
}

interface LineChartVizProps {
  data: Record<string, unknown>[];
  xKey: string;
  series: LineSeries[];
  height?: number;
}

export function LineChartViz({ data, xKey, series, height = 220 }: LineChartVizProps) {
  return (
    <ResponsiveContainer width="100%" height={height}>
      <LineChart data={data} margin={{ left: -8, right: 12, top: 4, bottom: 4 }}>
        <CartesianGrid {...gridProps} vertical={false} />
        <XAxis dataKey={xKey} {...axisProps} />
        <YAxis {...axisProps} />
        <Tooltip content={<ThemedTooltip />} />
        {series.map((s) => (
          <Line
            key={s.key}
            type="monotone"
            dataKey={s.key}
            name={s.label}
            stroke={s.color}
            strokeWidth={2}
            strokeDasharray={s.strokeDasharray}
            dot={s.dot !== false ? { r: 3, fill: s.color, strokeWidth: 0 } : false}
            activeDot={{ r: 4 }}
          />
        ))}
        {series.length > 1 && <Legend wrapperStyle={{ fontSize: 10, color: 'var(--text-secondary)' }} />}
      </LineChart>
    </ResponsiveContainer>
  );
}

// ── Donut Chart ───────────────────────────────────────────────────────────────

interface DonutSlice {
  name: string;
  value: number;
  color: string;
}

interface DonutChartVizProps {
  data: DonutSlice[];
  height?: number;
  innerRadius?: number;
  outerRadius?: number;
  centerLabel?: string;
  centerValue?: string | number;
  onSliceClick?: (slice: DonutSlice) => void;
}

const RADIAN = Math.PI / 180;

function DonutLabel({ cx, cy, midAngle, innerRadius, outerRadius, percent }: any) {
  if (percent < 0.05) return null;
  const radius = innerRadius + (outerRadius - innerRadius) * 0.5;
  const x = cx + radius * Math.cos(-midAngle * RADIAN);
  const y = cy + radius * Math.sin(-midAngle * RADIAN);
  return (
    <text x={x} y={y} fill="white" textAnchor="middle" dominantBaseline="central" style={{ fontSize: 10, fontWeight: 700 }}>
      {`${(percent * 100).toFixed(0)}%`}
    </text>
  );
}

export function DonutChartViz({
  data,
  height = 220,
  innerRadius = 60,
  outerRadius = 90,
  centerLabel,
  centerValue,
  onSliceClick,
}: DonutChartVizProps) {
  const total = data.reduce((s, d) => s + d.value, 0);
  return (
    <ResponsiveContainer width="100%" height={height}>
      <PieChart>
        <Pie
          data={data}
          cx="50%"
          cy="50%"
          innerRadius={innerRadius}
          outerRadius={outerRadius}
          paddingAngle={2}
          dataKey="value"
          labelLine={false}
          label={DonutLabel}
          onClick={onSliceClick ? (entry) => onSliceClick(entry as DonutSlice) : undefined}
          style={onSliceClick ? { cursor: 'pointer' } : undefined}
        >
          {data.map((entry, i) => (
            <Cell key={i} fill={entry.color} stroke="transparent" />
          ))}
        </Pie>
        <Tooltip content={<ThemedTooltip />} />
        <Legend
          iconType="circle"
          iconSize={8}
          wrapperStyle={{ fontSize: 10, color: 'var(--text-secondary)' }}
        />
        {centerLabel && (
          <text
            x="50%" y="46%"
            textAnchor="middle"
            dominantBaseline="middle"
            style={{ fill: 'var(--text-muted)', fontSize: 10 }}
          >
            {centerLabel}
          </text>
        )}
        {centerValue !== undefined && (
          <text
            x="50%" y="56%"
            textAnchor="middle"
            dominantBaseline="middle"
            style={{ fill: 'var(--text-primary)', fontSize: 20, fontWeight: 800 }}
          >
            {total.toLocaleString()}
          </text>
        )}
      </PieChart>
    </ResponsiveContainer>
  );
}

export { ThemedTooltip };
