'use client';

import React from 'react';
import AppShell from '@/components/layout/AppShell';
import StockTable from '@/components/inventory/StockTable';

export default function GateStockPage() {
  return (
    <AppShell allowedRoles={['GATE', 'GATE_OPERATOR', 'ADMIN']} pageTitle="Gate Stock Levels">
      <div className="space-y-6">
        <StockTable
          title="Gate Material Stock Status"
          subtitle="Reference stock levels before clearing inbound shipments and dispatches."
        />
      </div>
    </AppShell>
  );
}
