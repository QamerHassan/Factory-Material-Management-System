'use client';

import React from 'react';
import AppShell from '@/components/layout/AppShell';
import StockTable from '@/components/inventory/StockTable';

export default function EmployeeStockPage() {
  return (
    <AppShell requiredRole="Employee">
      <div className="space-y-6">
        <StockTable
          title="Material Availability Catalog"
          subtitle="Check real-time stock levels before submitting material requisition requests."
        />
      </div>
    </AppShell>
  );
}
