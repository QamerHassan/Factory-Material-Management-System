'use client';

import { useTheme } from 'next-themes';
import { Sun, Moon, Monitor } from 'lucide-react';
import { useEffect, useState } from 'react';

const themes = [
  { value: 'light', icon: Sun, label: 'Light mode' },
  { value: 'dark', icon: Moon, label: 'Dark mode' },
  { value: 'system', icon: Monitor, label: 'System default' },
] as const;

export function ThemeToggle() {
  const { theme, setTheme } = useTheme();
  const [mounted, setMounted] = useState(false);

  // Avoid hydration mismatch — only render after mount
  useEffect(() => setMounted(true), []);
  if (!mounted) return <div className="w-9 h-9" />;

  const current = themes.find((t) => t.value === theme) ?? themes[1];
  const next = themes[(themes.findIndex((t) => t.value === theme) + 1) % themes.length];
  const CurrentIcon = current.icon;

  return (
    <button
      id="theme-toggle-btn"
      onClick={() => setTheme(next.value)}
      aria-label={`Switch to ${next.label}`}
      title={`Current: ${current.label}. Click for ${next.label}`}
      className="relative p-2 rounded-xl border border-transparent
        hover:border-[var(--border-base)] hover:bg-[var(--bg-surface)]
        text-[var(--text-secondary)] hover:text-[var(--text-primary)]
        transition-all duration-200 focus-visible:outline-2
        focus-visible:outline-[var(--color-primary)] focus-visible:outline-offset-2"
    >
      <CurrentIcon className="w-4 h-4" />
    </button>
  );
}
