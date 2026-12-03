'use client';

import React from 'react';
import { RequestStatus } from '@/types/requests';

const STATUS_CONFIG: Record<string, { label: string; bg: string; text: string; border: string }> = {
  DRAFT:             { label: 'Draft',             bg: 'rgba(100, 116, 139, 0.12)', text: '#64748b', border: 'rgba(100, 116, 139, 0.3)' },
  SUBMITTED:         { label: 'Submitted',         bg: 'rgba(59, 130, 246, 0.12)',  text: '#2563eb', border: 'rgba(59, 130, 246, 0.3)' },
  PENDING_CHECK:     { label: 'Pending Check',     bg: 'rgba(245, 158, 11, 0.12)',  text: '#d97706', border: 'rgba(245, 158, 11, 0.3)' },
  REJECTED_CHECK:    { label: 'Rejected (Check)',  bg: 'rgba(244, 63, 94, 0.12)',   text: '#e11d48', border: 'rgba(244, 63, 94, 0.3)' },
  CHECKED:           { label: 'Checked',           bg: 'rgba(14, 165, 233, 0.12)',  text: '#0284c7', border: 'rgba(14, 165, 233, 0.3)' },
  PENDING_APPROVAL:  { label: 'Pending Approval',  bg: 'rgba(168, 85, 247, 0.12)',  text: '#9333ea', border: 'rgba(168, 85, 247, 0.3)' },
  REJECTED_APPROVAL: { label: 'Rejected',          bg: 'rgba(244, 63, 94, 0.12)',   text: '#e11d48', border: 'rgba(244, 63, 94, 0.3)' },
  APPROVED:          { label: 'Approved',          bg: 'rgba(16, 185, 129, 0.12)',  text: '#059669', border: 'rgba(16, 185, 129, 0.3)' },
  READY_FOR_GATE:    { label: 'Ready for Gate',    bg: 'rgba(6, 182, 212, 0.12)',   text: '#0891b2', border: 'rgba(6, 182, 212, 0.3)' },
  COMPLETED:         { label: 'Completed',         bg: 'rgba(16, 185, 129, 0.18)',  text: '#047857', border: 'rgba(16, 185, 129, 0.4)' },
  CANCELLED:         { label: 'Cancelled',         bg: 'rgba(100, 116, 139, 0.15)', text: '#475569', border: 'rgba(100, 116, 139, 0.3)' },
  EXPIRED:           { label: 'Expired',           bg: 'rgba(244, 63, 94, 0.12)',   text: '#e11d48', border: 'rgba(244, 63, 94, 0.3)' },
};

interface RequestStatusBadgeProps {
  status: string;
  size?: 'sm' | 'md';
}

export function RequestStatusBadge({ status, size = 'md' }: RequestStatusBadgeProps) {
  const cfg = STATUS_CONFIG[status] ?? {
    label: status,
    bg: 'var(--bg-elevated)',
    text: 'var(--text-secondary)',
    border: 'var(--border-base)',
  };
  const sizeClasses = size === 'sm' ? 'text-[10px] px-2 py-0.5' : 'text-xs px-2.5 py-1';
  return (
    <span
      className={`inline-flex items-center font-semibold rounded-full uppercase tracking-wide ${sizeClasses}`}
      style={{
        backgroundColor: cfg.bg,
        color: cfg.text,
        border: `1px solid ${cfg.border}`,
      }}
    >
      {cfg.label}
    </span>
  );
}

export function RequestTypeBadge({ type }: { type: string }) {
  const isIn = type === 'IN';
  return (
    <span
      className="inline-flex items-center text-xs font-bold px-2.5 py-1 rounded-full uppercase tracking-wide"
      style={
        isIn
          ? {
              backgroundColor: 'rgba(6, 182, 212, 0.12)',
              color: '#0891b2',
              border: '1px solid rgba(6, 182, 212, 0.3)',
            }
          : {
              backgroundColor: 'rgba(249, 115, 22, 0.12)',
              color: '#ea580c',
              border: '1px solid rgba(249, 115, 22, 0.3)',
            }
      }
    >
      {isIn ? '↓ IN' : '↑ OUT'}
    </span>
  );
}
