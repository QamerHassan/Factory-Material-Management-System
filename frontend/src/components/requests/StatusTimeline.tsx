'use client';

import React from 'react';
import { StatusHistoryEntry } from '@/types/requests';
import { CheckCircle2, Circle, XCircle, Clock, ChevronRight } from 'lucide-react';

const STATUS_ICON: Record<string, React.ReactNode> = {
  DRAFT:             <Circle className="w-4 h-4" style={{ color: 'var(--text-muted)' }} />,
  SUBMITTED:         <CheckCircle2 className="w-4 h-4" style={{ color: '#2563eb' }} />,
  PENDING_CHECK:     <Clock className="w-4 h-4" style={{ color: '#d97706' }} />,
  CHECKED:           <CheckCircle2 className="w-4 h-4" style={{ color: '#0284c7' }} />,
  REJECTED_CHECK:    <XCircle className="w-4 h-4" style={{ color: '#e11d48' }} />,
  PENDING_APPROVAL:  <Clock className="w-4 h-4" style={{ color: '#9333ea' }} />,
  APPROVED:          <CheckCircle2 className="w-4 h-4" style={{ color: '#059669' }} />,
  REJECTED_APPROVAL: <XCircle className="w-4 h-4" style={{ color: '#e11d48' }} />,
  READY_FOR_GATE:    <Clock className="w-4 h-4" style={{ color: '#0891b2' }} />,
  COMPLETED:         <CheckCircle2 className="w-4 h-4" style={{ color: '#059669' }} />,
  CANCELLED:         <XCircle className="w-4 h-4" style={{ color: 'var(--text-muted)' }} />,
};

interface StatusTimelineProps {
  history: StatusHistoryEntry[];
}

const fmt = (dt: string) =>
  new Date(dt).toLocaleString('en-US', {
    month: 'short', day: 'numeric', year: 'numeric',
    hour: '2-digit', minute: '2-digit',
  });

export function StatusTimeline({ history }: StatusTimelineProps) {
  if (!history.length) {
    return <p className="text-sm italic" style={{ color: 'var(--text-muted)' }}>No status history available.</p>;
  }

  return (
    <ol className="relative space-y-0">
      {history.map((entry, idx) => {
        const isLast = idx === history.length - 1;
        return (
          <li key={entry.id} className="flex gap-3">
            {/* Spine */}
            <div className="flex flex-col items-center">
              <div
                className="flex-shrink-0 w-8 h-8 rounded-full flex items-center justify-center z-10"
                style={{
                  background: 'var(--bg-elevated)',
                  border: '1px solid var(--border-base)',
                }}
              >
                {STATUS_ICON[entry.toStatus] ?? <Circle className="w-4 h-4" style={{ color: 'var(--text-muted)' }} />}
              </div>
              {!isLast && (
                <div
                  className="w-px flex-1 my-1"
                  style={{ background: 'var(--border-base)' }}
                />
              )}
            </div>
            {/* Content */}
            <div className={`pb-4 flex-1 min-w-0 ${isLast ? '' : ''}`}>
              <div className="flex items-center gap-2 flex-wrap">
                {entry.fromStatus && (
                  <>
                    <span className="text-xs font-mono font-semibold" style={{ color: 'var(--text-muted)' }}>
                      {entry.fromStatus.replace(/_/g, ' ')}
                    </span>
                    <ChevronRight className="w-3 h-3" style={{ color: 'var(--text-muted)' }} />
                  </>
                )}
                <span className="text-xs font-mono font-bold" style={{ color: 'var(--text-primary)' }}>
                  {entry.toStatus.replace(/_/g, ' ')}
                </span>
              </div>
              <p className="text-[11px] mt-0.5" style={{ color: 'var(--text-muted)' }}>
                {fmt(entry.changedAt)}
                {entry.changedByName && (
                  <span className="ml-1" style={{ color: 'var(--text-secondary)' }}>· {entry.changedByName}</span>
                )}
              </p>
              {entry.comment && (
                <p className="text-xs mt-1 italic" style={{ color: 'var(--text-secondary)' }}>"{entry.comment}"</p>
              )}
            </div>
          </li>
        );
      })}
    </ol>
  );
}
