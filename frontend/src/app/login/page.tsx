'use client';

import React, { useState } from 'react';
import { useRouter } from 'next/navigation';
import { useAuth } from '@/contexts/AuthContext';
import { getHomeRouteForRole } from '@/lib/navigation';
import { 
  Factory, 
  Lock, 
  User as UserIcon, 
  Eye, 
  EyeOff, 
  ShieldCheck, 
  ArrowRight, 
  AlertCircle,
  Sparkles,
  CheckCircle2
} from 'lucide-react';
import { ThemeToggle } from '@/components/common/ThemeToggle';

const DEMO_ACCOUNTS = [
  { role: 'Admin', user: 'Admin', pass: '5121472', label: 'System Admin', badge: 'rgba(244,63,94,0.15)', text: '#f43f5e', border: 'rgba(244,63,94,0.3)' },
  { role: 'Employee', user: 'employee', pass: 'Employee123!', label: 'Requester', badge: 'rgba(59,130,246,0.15)', text: '#3b82f6', border: 'rgba(59,130,246,0.3)' },
  { role: 'Checker', user: 'checker', pass: 'Checker123!', label: 'Inspector', badge: 'rgba(245,158,11,0.15)', text: '#d97706', border: 'rgba(245,158,11,0.3)' },
  { role: 'Manager', user: 'manager', pass: 'Manager123!', label: 'Approver', badge: 'rgba(16,185,129,0.15)', text: '#059669', border: 'rgba(16,185,129,0.3)' },
  { role: 'Gate', user: 'gate', pass: 'Gate123!', label: 'Gate Operator', badge: 'rgba(168,85,247,0.15)', text: '#9333ea', border: 'rgba(168,85,247,0.3)' },
];

export default function LoginPage() {
  const router = useRouter();
  const { login } = useAuth();

  const [usernameOrEmail, setUsernameOrEmail] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [rememberMe, setRememberMe] = useState(true);
  const [isLoading, setIsLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!usernameOrEmail.trim() || !password.trim()) {
      setErrorMessage('Please enter both username and password.');
      return;
    }

    setIsLoading(true);
    setErrorMessage(null);

    try {
      const response = await login({
        usernameOrEmail: usernameOrEmail.trim(),
        password: password.trim(),
      });

      const destination = getHomeRouteForRole(response.user.role);
      router.push(destination);
    } catch (err: any) {
      const msg = err.response?.data?.message || err.message || 'Login failed. Please check your credentials.';
      setErrorMessage(msg);
    } finally {
      setIsLoading(false);
    }
  };

  const handleQuickFill = (user: string, pass: string) => {
    setUsernameOrEmail(user);
    setPassword(pass);
    setErrorMessage(null);
  };

  return (
    <main
      className="relative min-h-screen flex flex-col justify-center items-center p-4 sm:p-6 lg:p-8 overflow-hidden"
      style={{ background: 'var(--bg-base)', color: 'var(--text-primary)' }}
    >
      {/* Top bar with ThemeToggle */}
      <div className="absolute top-4 right-4 z-20">
        <ThemeToggle />
      </div>

      {/* Ambient Glows */}
      <div className="absolute top-1/4 -left-48 w-96 h-96 rounded-full blur-3xl pointer-events-none opacity-20" style={{ background: 'var(--color-primary)' }} />
      <div className="absolute bottom-1/4 -right-48 w-96 h-96 rounded-full blur-3xl pointer-events-none opacity-15" style={{ background: '#6366f1' }} />

      {/* Main Container */}
      <div className="relative w-full max-w-md z-10">
        {/* Brand Header */}
        <div className="text-center mb-8">
          <div
            className="inline-flex items-center justify-center p-3 rounded-2xl shadow-lg mb-4"
            style={{
              background: 'rgba(6, 182, 212, 0.1)',
              border: '1px solid rgba(6, 182, 212, 0.3)',
              color: 'var(--color-primary)',
            }}
          >
            <Factory className="w-8 h-8" />
          </div>
          <h1 className="text-3xl font-extrabold tracking-tight sm:text-4xl" style={{ color: 'var(--text-primary)' }}>
            Factory <span style={{ color: 'var(--color-primary)' }}>MMS</span>
          </h1>
          <p className="mt-2 text-sm" style={{ color: 'var(--text-secondary)' }}>
            Material Management &amp; Tracking Lifecycle System
          </p>
        </div>

        {/* Card */}
        <div
          className="backdrop-blur-xl rounded-3xl p-6 sm:p-8 shadow-2xl relative"
          style={{
            background: 'var(--bg-surface)',
            border: '1px solid var(--border-base)',
          }}
        >
          <div
            className="absolute -top-px left-10 right-10 h-px"
            style={{
              background: 'linear-gradient(90deg, transparent, var(--color-primary), transparent)',
            }}
          />

          {/* Error Banner */}
          {errorMessage && (
            <div
              className="mb-6 p-4 rounded-xl flex items-start gap-3 text-sm"
              style={{
                background: 'rgba(244, 63, 94, 0.1)',
                border: '1px solid rgba(244, 63, 94, 0.3)',
                color: 'var(--color-danger)',
              }}
            >
              <AlertCircle className="w-5 h-5 shrink-0 mt-0.5" />
              <div className="flex-1 font-medium">{errorMessage}</div>
            </div>
          )}

          <form onSubmit={handleSubmit} className="space-y-5">
            {/* Username/Email Input */}
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-2" style={{ color: 'var(--text-secondary)' }}>
                Username or Email
              </label>
              <div className="relative">
                <div className="absolute inset-y-0 left-0 pl-3.5 flex items-center pointer-events-none" style={{ color: 'var(--text-muted)' }}>
                  <UserIcon className="w-5 h-5" />
                </div>
                <input
                  id="login-username"
                  type="text"
                  value={usernameOrEmail}
                  onChange={(e) => setUsernameOrEmail(e.target.value)}
                  placeholder="admin or user@factory.internal"
                  autoComplete="username"
                  required
                  className="w-full pl-11 pr-4 py-3 rounded-xl transition-all text-sm outline-none"
                  style={{
                    background: 'var(--input-bg)',
                    border: '1px solid var(--border-base)',
                    color: 'var(--text-primary)',
                  }}
                />
              </div>
            </div>

            {/* Password Input */}
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-2" style={{ color: 'var(--text-secondary)' }}>
                Password
              </label>
              <div className="relative">
                <div className="absolute inset-y-0 left-0 pl-3.5 flex items-center pointer-events-none" style={{ color: 'var(--text-muted)' }}>
                  <Lock className="w-5 h-5" />
                </div>
                <input
                  id="login-password"
                  type={showPassword ? 'text' : 'password'}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder="••••••••••••"
                  autoComplete="current-password"
                  required
                  className="w-full pl-11 pr-11 py-3 rounded-xl transition-all text-sm font-mono outline-none"
                  style={{
                    background: 'var(--input-bg)',
                    border: '1px solid var(--border-base)',
                    color: 'var(--text-primary)',
                  }}
                />
                <button
                  type="button"
                  onClick={() => setShowPassword(!showPassword)}
                  className="absolute inset-y-0 right-0 pr-3.5 flex items-center transition-colors"
                  style={{ color: 'var(--text-muted)' }}
                >
                  {showPassword ? <EyeOff className="w-5 h-5" /> : <Eye className="w-5 h-5" />}
                </button>
              </div>
            </div>

            {/* Remember Me */}
            <div className="flex items-center justify-between text-sm">
              <label className="flex items-center gap-2 cursor-pointer select-none">
                <input
                  type="checkbox"
                  checked={rememberMe}
                  onChange={(e) => setRememberMe(e.target.checked)}
                  className="w-4 h-4 rounded"
                />
                <span className="text-xs" style={{ color: 'var(--text-secondary)' }}>Remember session</span>
              </label>
              <span className="text-xs flex items-center gap-1" style={{ color: 'var(--text-muted)' }}>
                <ShieldCheck className="w-3.5 h-3.5" style={{ color: 'var(--color-primary)' }} />
                JWT + Refresh
              </span>
            </div>

            {/* Submit Button */}
            <button
              id="login-submit-btn"
              type="submit"
              disabled={isLoading}
              className="w-full py-3.5 px-4 rounded-xl font-bold text-sm tracking-wide shadow-lg disabled:opacity-60 disabled:cursor-not-allowed transition-all flex items-center justify-center gap-2"
              style={{
                background: 'var(--color-primary)',
                color: 'var(--color-primary-fg)',
              }}
            >
              {isLoading ? (
                <div className="w-5 h-5 border-2 border-current border-t-transparent rounded-full animate-spin" />
              ) : (
                <>
                  <span>Sign In to System</span>
                  <ArrowRight className="w-4 h-4" />
                </>
              )}
            </button>
          </form>

          {/* Demo Accounts Quick-Select */}
          <div className="mt-8 pt-6" style={{ borderTop: '1px solid var(--border-base)' }}>
            <div className="flex items-center justify-between mb-3">
              <span className="text-xs font-medium flex items-center gap-1.5" style={{ color: 'var(--text-secondary)' }}>
                <Sparkles className="w-3.5 h-3.5" style={{ color: 'var(--color-warning)' }} />
                Demo Credentials (Click to Fill)
              </span>
            </div>
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
              {DEMO_ACCOUNTS.map((acc) => (
                <button
                  key={acc.role}
                  type="button"
                  onClick={() => handleQuickFill(acc.user, acc.pass)}
                  className="text-left p-2 rounded-xl text-xs transition-all hover:scale-[1.02] active:scale-[0.98]"
                  style={{
                    backgroundColor: acc.badge,
                    color: acc.text,
                    border: `1px solid ${acc.border}`,
                  }}
                >
                  <div className="font-semibold">{acc.role}</div>
                  <div className="text-[10px] opacity-80">{acc.label}</div>
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Footer info */}
        <div className="mt-8 text-center text-xs flex items-center justify-center gap-2" style={{ color: 'var(--text-muted)' }}>
          <span>Factory MMS v1.0</span>
          <span>•</span>
          <span>Production Ready Architecture</span>
        </div>
      </div>
    </main>
  );
}
