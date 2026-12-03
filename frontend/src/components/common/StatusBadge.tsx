import React from 'react';

interface StatusBadgeProps {
  isActive?: boolean;
  isLowStock?: boolean;
  customText?: string;
  className?: string;
}

export function StatusBadge({ isActive, isLowStock, customText, className = '' }: StatusBadgeProps) {
  if (isLowStock) {
    return (
      <span
        className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-[11px] font-semibold tracking-wide uppercase ${className}`}
        style={{
          background: 'rgba(244, 63, 94, 0.12)',
          color: 'var(--color-danger)',
          border: '1px solid rgba(244, 63, 94, 0.3)',
        }}
      >
        <span className="w-1.5 h-1.5 rounded-full animate-pulse" style={{ background: 'var(--color-danger)' }} />
        {customText || 'Low Stock'}
      </span>
    );
  }

  if (isActive === undefined) return null;

  return (
    <span
      className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-[11px] font-semibold tracking-wide uppercase ${className}`}
      style={
        isActive
          ? {
              background: 'rgba(16, 185, 129, 0.12)',
              color: 'var(--color-success)',
              border: '1px solid rgba(16, 185, 129, 0.3)',
            }
          : {
              background: 'var(--bg-elevated)',
              color: 'var(--text-secondary)',
              border: '1px solid var(--border-base)',
            }
      }
    >
      <span
        className="w-1.5 h-1.5 rounded-full"
        style={{
          background: isActive ? 'var(--color-success)' : 'var(--text-muted)',
        }}
      />
      {customText || (isActive ? 'Active' : 'Inactive')}
    </span>
  );
}
