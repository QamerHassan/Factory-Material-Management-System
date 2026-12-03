'use client';

/**
 * ChartCard — universal wrapper for all dashboard charts.
 * Provides: title, subtitle, date-range selector, loading skeleton,
 * empty state, error state with retry, and lazy loading.
 */
import React, { Suspense } from 'react';
import { RefreshCw, AlertCircle, BarChart3 } from 'lucide-react';

export type DateRange = 7 | 30 | 90;

interface ChartCardProps {
  title: string;
  subtitle?: string;
  loading?: boolean;
  error?: string | null;
  onRetry?: () => void;
  empty?: boolean;
  emptyMessage?: string;
  dateRange?: DateRange;
  onDateRangeChange?: (range: DateRange) => void;
  showDateRange?: boolean;
  height?: number;
  children: React.ReactNode;
  ariaLabel?: string;
  className?: string;
}

function Skeleton({ height }: { height: number }) {
  return (
    <div
      className="w-full rounded-xl animate-pulse"
      style={{ height }}
      aria-hidden="true"
    >
      <div className="h-full w-full bg-[var(--bg-elevated)] rounded-xl" />
    </div>
  );
}

export function ChartCard({
  title,
  subtitle,
  loading = false,
  error = null,
  onRetry,
  empty = false,
  emptyMessage = 'No data available for this period.',
  dateRange,
  onDateRangeChange,
  showDateRange = false,
  height = 260,
  children,
  ariaLabel,
  className = '',
}: ChartCardProps) {
  return (
    <div
      className={`rounded-2xl border border-[var(--border-base)] bg-[var(--bg-surface)] p-4 sm:p-5 flex flex-col gap-3 ${className}`}
      role="img"
      aria-label={ariaLabel ?? title}
    >
      {/* Header */}
      <div className="flex items-start justify-between gap-2 flex-wrap">
        <div>
          <h3 className="text-sm font-semibold text-[var(--text-primary)] leading-tight">{title}</h3>
          {subtitle && (
            <p className="text-xs text-[var(--text-secondary)] mt-0.5">{subtitle}</p>
          )}
        </div>

        <div className="flex items-center gap-2 flex-shrink-0">
          {/* Date-range pills */}
          {showDateRange && onDateRangeChange && (
            <div className="flex items-center gap-1 bg-[var(--bg-elevated)] rounded-lg p-0.5">
              {([7, 30, 90] as DateRange[]).map((d) => (
                <button
                  key={d}
                  onClick={() => onDateRangeChange(d)}
                  aria-pressed={dateRange === d}
                  className={`text-[10px] font-semibold px-2 py-1 rounded-md transition-all ${
                    dateRange === d
                      ? 'bg-[var(--color-primary)] text-[var(--color-primary-fg)]'
                      : 'text-[var(--text-muted)] hover:text-[var(--text-secondary)]'
                  }`}
                >
                  {d}d
                </button>
              ))}
            </div>
          )}

          {/* Retry button */}
          {error && onRetry && (
            <button
              onClick={onRetry}
              aria-label="Retry loading chart"
              className="p-1.5 rounded-lg text-[var(--text-muted)] hover:text-[var(--color-primary)] hover:bg-[var(--bg-elevated)] transition-all"
            >
              <RefreshCw className="w-3.5 h-3.5" />
            </button>
          )}
        </div>
      </div>

      {/* Body */}
      <div style={{ minHeight: height }}>
        {loading ? (
          <Skeleton height={height} />
        ) : error ? (
          <div
            className="flex flex-col items-center justify-center gap-2 text-center rounded-xl border border-dashed border-[var(--border-base)]"
            style={{ height }}
            role="alert"
          >
            <AlertCircle className="w-6 h-6 text-[var(--color-danger)]" />
            <p className="text-xs text-[var(--text-secondary)] max-w-xs">{error}</p>
            {onRetry && (
              <button
                onClick={onRetry}
                className="text-xs font-medium text-[var(--color-primary)] hover:underline"
              >
                Try again
              </button>
            )}
          </div>
        ) : empty ? (
          <div
            className="flex flex-col items-center justify-center gap-2 text-center rounded-xl border border-dashed border-[var(--border-base)]"
            style={{ height }}
          >
            <BarChart3 className="w-6 h-6 text-[var(--text-muted)]" />
            <p className="text-xs text-[var(--text-secondary)]">{emptyMessage}</p>
          </div>
        ) : (
          <Suspense fallback={<Skeleton height={height} />}>{children}</Suspense>
        )}
      </div>
    </div>
  );
}
