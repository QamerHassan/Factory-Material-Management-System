'use client';

import React, { use } from 'react';
import AppShell from '@/components/layout/AppShell';
import MaterialDetailView from '@/components/inventory/MaterialDetailView';

interface PageProps {
  params: Promise<{ id: string }>;
}

export default function ManagerMaterialDetailPage({ params }: PageProps) {
  const { id } = use(params);

  return (
    <AppShell requiredRole="Manager">
      <MaterialDetailView materialId={id} backUrl="/manager/inventory" />
    </AppShell>
  );
}
