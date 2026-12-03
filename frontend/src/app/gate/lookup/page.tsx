'use client';

import { useEffect } from 'react';
import { useRouter } from 'next/navigation';

export default function GateLookupRedirect() {
  const router = useRouter();
  useEffect(() => {
    router.replace('/gate?tab=verify');
  }, [router]);

  return null;
}
