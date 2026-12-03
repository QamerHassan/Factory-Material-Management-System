'use client';

import React from 'react';
import { BatchExpiryBadge } from '@/components/inventory/StockStatusBadge';
import { ThemeToggle } from '@/components/common/ThemeToggle';

export default function BadgesPreviewPage() {
  const now = new Date();
  const in45Days = new Date(now.getTime() + 45 * 24 * 60 * 60 * 1000).toISOString();
  const in15Days = new Date(now.getTime() + 15 * 24 * 60 * 60 * 1000).toISOString();
  const in3Days = new Date(now.getTime() + 3 * 24 * 60 * 60 * 1000).toISOString();
  const expiredDate = new Date(now.getTime() - 2 * 24 * 60 * 60 * 1000).toISOString();

  return (
    <div className="min-h-screen p-8 space-y-6" style={{ background: 'var(--bg-base)', color: 'var(--text-primary)' }}>
      <div className="flex items-center justify-between border-b pb-4" style={{ borderColor: 'var(--border-base)' }}>
        <div>
          <h1 className="text-2xl font-bold">Batch Expiry Badges Preview</h1>
          <p className="text-sm" style={{ color: 'var(--text-secondary)' }}>
            Green (&gt;30d), Amber (7-30d), Red (≤7d / Expired)
          </p>
        </div>
        <ThemeToggle />
      </div>

      <div id="badges-container" className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-4 p-6 rounded-xl" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div id="badge-optimal" className="flex flex-col gap-2 p-4 rounded-lg" style={{ background: 'var(--bg-elevated)' }}>
          <span className="text-xs font-semibold" style={{ color: 'var(--text-secondary)' }}>Optimal (&gt;30d)</span>
          <BatchExpiryBadge expiryDate={in45Days} status="AVAILABLE" />
        </div>

        <div id="badge-warning" className="flex flex-col gap-2 p-4 rounded-lg" style={{ background: 'var(--bg-elevated)' }}>
          <span className="text-xs font-semibold" style={{ color: 'var(--text-secondary)' }}>Expiring Soon (15d)</span>
          <BatchExpiryBadge expiryDate={in15Days} status="AVAILABLE" />
        </div>

        <div id="badge-critical" className="flex flex-col gap-2 p-4 rounded-lg" style={{ background: 'var(--bg-elevated)' }}>
          <span className="text-xs font-semibold" style={{ color: 'var(--text-secondary)' }}>Critical (≤3d)</span>
          <BatchExpiryBadge expiryDate={in3Days} status="AVAILABLE" />
        </div>

        <div id="badge-expired" className="flex flex-col gap-2 p-4 rounded-lg" style={{ background: 'var(--bg-elevated)' }}>
          <span className="text-xs font-semibold" style={{ color: 'var(--text-secondary)' }}>Expired</span>
          <BatchExpiryBadge expiryDate={expiredDate} status="EXPIRED" />
        </div>
      </div>
    </div>
  );
}
