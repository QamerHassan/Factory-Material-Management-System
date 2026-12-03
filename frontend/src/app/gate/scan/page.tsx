'use client';

import { useEffect } from 'react';
import { useRouter } from 'next/navigation';

export default function GateScanRedirect() {
  const router = useRouter();
  useEffect(() => {
    router.replace('/gate?tab=verify');
  }, [router]);

  return null;
}
