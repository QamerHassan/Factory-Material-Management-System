import React from 'react';
import { X, AlertCircle } from 'lucide-react';

interface FormModalProps {
  isOpen: boolean;
  title: string;
  subtitle?: string;
  error?: string | null;
  isLoading?: boolean;
  submitText?: string;
  children: React.ReactNode;
  onClose: () => void;
  onSubmit: (e: React.FormEvent) => void;
  maxWidth?: 'sm' | 'md' | 'lg' | 'xl' | '2xl';
}

export function FormModal({
  isOpen,
  title,
  subtitle,
  error,
  isLoading = false,
  submitText = 'Save Changes',
  children,
  onClose,
  onSubmit,
  maxWidth = 'lg',
}: FormModalProps) {
  if (!isOpen) return null;

  const maxWidthClass = {
    sm: 'max-w-sm',
    md: 'max-w-md',
    lg: 'max-w-lg',
    xl: 'max-w-xl',
    '2xl': 'max-w-2xl',
  }[maxWidth];

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center p-4 backdrop-blur-sm animate-in fade-in duration-200"
      style={{ background: 'rgba(0, 0, 0, 0.6)' }}
    >
      <div
        className={`w-full ${maxWidthClass} max-h-[90vh] flex flex-col rounded-2xl shadow-2xl relative animate-in zoom-in-95 duration-200`}
        style={{
          background: 'var(--bg-surface)',
          border: '1px solid var(--border-base)',
          color: 'var(--text-primary)',
        }}
        role="dialog"
        aria-modal="true"
      >
        {/* Header */}
        <div
          className="flex items-center justify-between px-6 py-5"
          style={{ borderBottom: '1px solid var(--border-base)' }}
        >
          <div>
            <h3 className="text-lg font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>{title}</h3>
            {subtitle && <p className="text-xs mt-0.5" style={{ color: 'var(--text-secondary)' }}>{subtitle}</p>}
          </div>
          <button
            type="button"
            onClick={onClose}
            disabled={isLoading}
            className="p-1.5 rounded-lg transition-colors"
            style={{ color: 'var(--text-secondary)' }}
            onMouseEnter={(e) => {
              (e.currentTarget as HTMLElement).style.color = 'var(--text-primary)';
              (e.currentTarget as HTMLElement).style.background = 'var(--bg-elevated)';
            }}
            onMouseLeave={(e) => {
              (e.currentTarget as HTMLElement).style.color = 'var(--text-secondary)';
              (e.currentTarget as HTMLElement).style.background = 'transparent';
            }}
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Server Error Alert Banner */}
        {error && (
          <div
            className="mx-6 mt-4 p-3 rounded-xl text-xs flex items-start gap-2.5"
            style={{
              background: 'rgba(244, 63, 94, 0.1)',
              border: '1px solid rgba(244, 63, 94, 0.25)',
              color: 'var(--color-danger)',
            }}
          >
            <AlertCircle className="w-4 h-4 shrink-0 mt-0.5" style={{ color: 'var(--color-danger)' }} />
            <span className="leading-relaxed">{error}</span>
          </div>
        )}

        {/* Form Body */}
        <form onSubmit={onSubmit} className="flex flex-col flex-1 overflow-hidden">
          <div className="flex-1 overflow-y-auto px-6 py-5 space-y-4">
            {children}
          </div>

          {/* Footer */}
          <div
            className="flex items-center justify-end gap-3 px-6 py-4"
            style={{
              borderTop: '1px solid var(--border-base)',
              background: 'var(--bg-elevated)',
            }}
          >
            <button
              type="button"
              onClick={onClose}
              disabled={isLoading}
              className="px-4 py-2 rounded-xl text-sm font-semibold transition-colors disabled:opacity-50"
              style={{
                background: 'var(--bg-surface)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-secondary)',
              }}
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={isLoading}
              className="px-5 py-2 rounded-xl text-sm font-bold transition-colors disabled:opacity-50 flex items-center gap-2 shadow-md"
              style={{
                background: 'var(--color-primary)',
                color: 'var(--color-primary-fg)',
              }}
            >
              {isLoading && (
                <span
                  className="w-4 h-4 border-2 border-current border-t-transparent rounded-full animate-spin"
                />
              )}
              {submitText}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
