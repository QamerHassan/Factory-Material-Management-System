'use client';

/**
 * ThemeProvider — wraps the app with next-themes for Light/Dark/System support.
 * Applies the theme class to <html> before hydration (no flash).
 */
import { ThemeProvider as NextThemesProvider } from 'next-themes';
import React from 'react';

export function ThemeProvider({ children }: { children: React.ReactNode }) {
  return (
    <NextThemesProvider
      attribute="class"
      defaultTheme="system"
      enableSystem
      disableTransitionOnChange={false}
      storageKey="fmms-theme"
    >
      {children}
    </NextThemesProvider>
  );
}
