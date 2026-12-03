'use client';

import React from 'react';
import Link from 'next/link';
import AppShell from '@/components/layout/AppShell';
import InventoryKpis from '@/components/inventory/InventoryKpis';
import StockTable from '@/components/inventory/StockTable';
import { FileText, ShieldCheck, Warehouse } from 'lucide-react';
import BatchExpiryPanel from '@/components/inventory/BatchExpiryPanel';

export default function AdminInventoryPage() {
  return (
    <AppShell requiredRole="Admin">
      <div className="space-y-6">
        {/* Top Header & Fast Navigation */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div>
            <h1 className="text-2xl font-bold tracking-tight flex items-center gap-2.5" style={{ color: 'var(--text-primary)' }}>
              <Warehouse className="w-6 h-6 text-amber-500" />
              Inventory &amp; Warehouse Management
            </h1>
            <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>
              Live material balances, ledger audit trails, and cryptographic consistency verification.
            </p>
          </div>
          <div className="flex items-center gap-2.5">
            <Link
              href="/admin/inventory/ledger"
              className="inline-flex items-center gap-2 px-3.5 py-2 text-xs font-semibold rounded-lg transition shadow-sm"
              style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              <FileText className="w-3.5 h-3.5 text-amber-500" />
              Global Ledger
            </Link>
            <Link
              href="/admin/inventory/reconcile"
              className="inline-flex items-center gap-2 px-3.5 py-2 text-xs font-semibold rounded-lg transition shadow-sm"
              style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
            >
              <ShieldCheck className="w-4 h-4" />
              Reconciliation
            </Link>
          </div>
        </div>

        {/* Real-time KPI Cards */}
        <InventoryKpis />

        {/* Batch Expiry Alerts */}
        <BatchExpiryPanel
          expiringDays={14}
          materialDetailPrefix="/admin/inventory/materials"
          showActions={true}
        />

        {/* Stock Data Table */}
        <StockTable
          rolePathPrefix="/admin/inventory"
          title="Stock Balance Register"
          subtitle="Real-time physical inventory calculated from append-only gate transactions."
        />
      </div>
    </AppShell>
  );
}
