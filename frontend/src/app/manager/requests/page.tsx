'use client';
import { AllRequestsList } from '@/components/requests/AllRequestsList';

export default function ManagerRequestsPage() {
  return (
    <AllRequestsList
      allowedRoles={['MANAGER', 'ADMIN']}
      pageTitle="All Requests"
      pageSubtitle="Read-only view of all factory material requests"
      detailBasePath="/manager/requests"
    />
  );
}
