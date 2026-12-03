'use client';

import React from 'react';
import AppShell from '@/components/layout/AppShell';
import GlobalLedgerView from '@/components/inventory/GlobalLedgerView';

export default function ManagerGlobalLedgerPage() {
  return (
    <AppShell requiredRole="Manager">
      <GlobalLedgerView role="Manager" baseInventoryUrl="/manager/inventory" />
    </AppShell>
  );
}
