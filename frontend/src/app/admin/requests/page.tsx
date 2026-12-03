'use client';
import { AllRequestsList } from '@/components/requests/AllRequestsList';

export default function AdminRequestsPage() {
  return (
    <AllRequestsList
      allowedRoles={['ADMIN']}
      pageTitle="All Requests (Admin)"
      pageSubtitle="Full visibility of all factory material requests"
      detailBasePath="/admin/requests"
    />
  );
}
