'use client';

import React from 'react';
import AppShell from '@/components/layout/AppShell';
import GlobalLedgerView from '@/components/inventory/GlobalLedgerView';

export default function AdminGlobalLedgerPage() {
  return (
    <AppShell requiredRole="Admin">
      <GlobalLedgerView role="Admin" baseInventoryUrl="/admin/inventory" />
    </AppShell>
  );
}
