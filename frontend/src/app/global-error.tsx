'use client';

import { useEffect } from 'react';
import Link from 'next/link';
import { RefreshCw, Home, AlertOctagon } from 'lucide-react';

export default function GlobalError({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  useEffect(() => {
    console.error('[GlobalError]', error);
  }, [error]);

  return (
    <html lang="en">
      <body style={{ margin: 0, background: '#020617', color: '#f1f5f9', fontFamily: 'system-ui, sans-serif' }}>
        <div
          style={{
            minHeight: '100vh',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: '1.5rem',
          }}
        >
          <div style={{ maxWidth: 480, width: '100%', textAlign: 'center' }}>
            <div
              style={{
                width: 80, height: 80,
                margin: '0 auto 1.5rem',
                borderRadius: '1.5rem',
                display: 'flex', alignItems: 'center', justifyContent: 'center',
                background: 'rgba(244,63,94,0.1)',
                border: '1px solid rgba(244,63,94,0.2)',
              }}
            >
              <AlertOctagon style={{ width: 40, height: 40, color: '#f43f5e' }} />
            </div>

            <div
              style={{
                fontSize: 80, fontWeight: 900, lineHeight: 1, marginBottom: 8,
                background: 'linear-gradient(135deg, #06b6d4, #f43f5e)',
                WebkitBackgroundClip: 'text',
                WebkitTextFillColor: 'transparent',
              }}
            >
              500
            </div>

            <h1 style={{ fontSize: 24, fontWeight: 700, marginBottom: 8 }}>Something went wrong</h1>
            <p style={{ fontSize: 14, color: '#94a3b8', marginBottom: 32, lineHeight: 1.6 }}>
              An unexpected error occurred. Our team has been notified.
              {error.digest && (
                <><br /><code style={{ fontSize: 11, color: '#64748b' }}>ID: {error.digest}</code></>
              )}
            </p>

            <div style={{ display: 'flex', gap: 12, justifyContent: 'center' }}>
              <button
                onClick={reset}
                style={{
                  display: 'inline-flex', alignItems: 'center', gap: 8,
                  padding: '10px 20px', borderRadius: 12,
                  background: '#06b6d4', color: '#020617',
                  fontWeight: 600, fontSize: 14, cursor: 'pointer', border: 'none',
                }}
              >
                <RefreshCw style={{ width: 16, height: 16 }} />
                Try Again
              </button>
              <a
                href="/"
                style={{
                  display: 'inline-flex', alignItems: 'center', gap: 8,
                  padding: '10px 20px', borderRadius: 12,
                  background: '#1e293b', color: '#94a3b8',
                  fontWeight: 600, fontSize: 14, textDecoration: 'none',
                  border: '1px solid #334155',
                }}
              >
                <Home style={{ width: 16, height: 16 }} />
                Go Home
              </a>
            </div>
          </div>
        </div>
      </body>
    </html>
  );
}
