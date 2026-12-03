'use client';

import React from 'react';
import { StockStatusType } from '@/types/inventory';
import { CheckCircle2, AlertTriangle, AlertOctagon, TrendingUp, Clock, AlertCircle, CheckCircle } from 'lucide-react';

interface Props {
  status: StockStatusType | string;
  className?: string;
}

export default function StockStatusBadge({ status, className = '' }: Props) {
  switch (status) {
    case 'OK':
      return (
        <span
          className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
          style={{ background: 'var(--color-success-subtle)', color: 'var(--color-success)', border: '1px solid var(--color-success-border)' }}
        >
          <CheckCircle2 className="w-3.5 h-3.5" />
          Optimal
        </span>
      );
    case 'LOW':
      return (
        <span
          className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
          style={{ background: 'var(--color-warning-subtle)', color: 'var(--color-warning)', border: '1px solid var(--color-warning-border)' }}
        >
          <AlertTriangle className="w-3.5 h-3.5" />
          Low Stock
        </span>
      );
    case 'OUT_OF_STOCK':
      return (
        <span
          className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
          style={{ background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', border: '1px solid var(--color-danger-border)' }}
        >
          <AlertOctagon className="w-3.5 h-3.5" />
          Out of Stock
        </span>
      );
    case 'OVERSTOCK':
      return (
        <span
          className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
          style={{ background: 'var(--color-info-subtle)', color: 'var(--color-info)', border: '1px solid var(--color-info-border)' }}
        >
          <TrendingUp className="w-3.5 h-3.5" />
          Overstock
        </span>
      );
    default:
      return (
        <span
          className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
          style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', border: '1px solid var(--border-base)' }}
        >
          {status}
        </span>
      );
  }
}

/**
 * BatchExpiryBadge:
 * Green: >30 days remaining
 * Amber: 7-30 days remaining
 * Red: <=7 days remaining (or critical)
 * Grey/Red: Expired or No Expiry
 * Compatible with both light and dark theme using theme tokens.
 */
export function BatchExpiryBadge({
  expiryDate,
  status,
  className = '',
}: {
  expiryDate?: string | Date | null;
  status?: string;
  className?: string;
}) {
  if (!expiryDate) {
    return (
      <span
        className={`inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
        style={{
          background: 'var(--bg-elevated, rgba(148, 163, 184, 0.1))',
          color: 'var(--text-muted, #94a3b8)',
          border: '1px solid var(--border-base, rgba(148, 163, 184, 0.2))',
        }}
      >
        <Clock className="w-3 h-3" />
        No Expiry
      </span>
    );
  }

  const expTime = new Date(expiryDate).getTime();
  const now = Date.now();
  const diffDays = Math.ceil((expTime - now) / (1000 * 60 * 60 * 24));

  if (status === 'EXPIRED' || diffDays <= 0) {
    return (
      <span
        className={`inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-bold ${className}`}
        style={{
          background: 'var(--color-danger-subtle, rgba(239, 68, 68, 0.1))',
          color: 'var(--color-danger, #ef4444)',
          border: '1px solid var(--color-danger-border, rgba(239, 68, 68, 0.25))',
        }}
      >
        <AlertOctagon className="w-3 h-3" />
        Expired
      </span>
    );
  }

  if (diffDays <= 7) {
    return (
      <span
        className={`inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-bold ${className}`}
        style={{
          background: 'var(--color-danger-subtle, rgba(239, 68, 68, 0.1))',
          color: 'var(--color-danger, #ef4444)',
          border: '1px solid var(--color-danger-border, rgba(239, 68, 68, 0.25))',
        }}
      >
        <AlertCircle className="w-3 h-3" />
        Critical (≤{diffDays}d)
      </span>
    );
  }

  if (diffDays <= 30) {
    return (
      <span
        className={`inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
        style={{
          background: 'var(--color-warning-subtle, rgba(245, 158, 11, 0.1))',
          color: 'var(--color-warning, #f59e0b)',
          border: '1px solid var(--color-warning-border, rgba(245, 158, 11, 0.25))',
        }}
      >
        <AlertTriangle className="w-3 h-3" />
        Expiring Soon ({diffDays}d)
      </span>
    );
  }

  return (
    <span
      className={`inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-medium ${className}`}
      style={{
        background: 'var(--color-success-subtle, rgba(16, 185, 129, 0.1))',
        color: 'var(--color-success, #10b981)',
        border: '1px solid var(--color-success-border, rgba(16, 185, 129, 0.25))',
      }}
    >
      <CheckCircle className="w-3 h-3" />
      Optimal (&gt;30d)
    </span>
  );
}
