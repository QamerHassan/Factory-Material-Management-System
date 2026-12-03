'use client';

import React from 'react';
import Link from 'next/link';
import AppShell from '@/components/layout/AppShell';
import InventoryKpis from '@/components/inventory/InventoryKpis';
import StockTable from '@/components/inventory/StockTable';
import BatchExpiryPanel from '@/components/inventory/BatchExpiryPanel';
import { FileText, Warehouse } from 'lucide-react';

export default function ManagerInventoryPage() {
  return (
    <AppShell requiredRole="Manager">
      <div className="space-y-6">
        {/* Top Header & Navigation */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div>
            <h1 className="text-2xl font-bold tracking-tight flex items-center gap-2.5" style={{ color: 'var(--text-primary)' }}>
              <Warehouse className="w-6 h-6 text-indigo-500" />
              Inventory & Material Stock
            </h1>
            <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
              Live material balances, consumption trends, and audit trail.
            </p>
          </div>
          <div className="flex items-center gap-2.5">
            <Link
              href="/manager/inventory/ledger"
              className="inline-flex items-center gap-2 px-3.5 py-2 text-xs font-semibold rounded-lg transition shadow-sm"
              style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              <FileText className="w-3.5 h-3.5 text-indigo-500" />
              Global Ledger
            </Link>
          </div>
        </div>

        {/* Real-time KPI Cards */}
        <InventoryKpis />

        {/* Batch Expiry Alerts — only renders when there are alerts */}
        <BatchExpiryPanel
          expiringDays={14}
          materialDetailPrefix="/manager/inventory/materials"
          showActions={true}
        />

        {/* Stock Data Table */}
        <StockTable
          rolePathPrefix="/manager/inventory"
          title="Stock Balance Register"
          subtitle="Real-time physical inventory calculated from append-only gate transactions."
        />
      </div>
    </AppShell>
  );
}
