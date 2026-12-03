'use client';

import React from 'react';
import AppShell from '@/components/layout/AppShell';
import StockTable from '@/components/inventory/StockTable';

export default function CheckerStockPage() {
  return (
    <AppShell requiredRole="Checker">
      <div className="space-y-6">
        <StockTable
          title="Warehouse Stock Register"
          subtitle="Reference current physical stock availability for inspection verifications."
        />
      </div>
    </AppShell>
  );
}
