import React, { useState, useRef, useEffect } from 'react';
import { ChevronDown, Search, Check, X } from 'lucide-react';
import { LookupItem } from '@/types/masterData';

interface SearchableSelectProps {
  label: string;
  options: LookupItem[];
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
  required?: boolean;
  disabled?: boolean;
  error?: string;
}

export function SearchableSelect({
  label,
  options,
  value,
  onChange,
  placeholder = 'Select option...',
  required = false,
  disabled = false,
  error,
}: SearchableSelectProps) {
  const [isOpen, setIsOpen] = useState(false);
  const [searchTerm, setSearchTerm] = useState('');
  const dropdownRef = useRef<HTMLDivElement>(null);

  const selectedOption = options.find((opt) => opt.id === value);

  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (dropdownRef.current && !dropdownRef.current.contains(e.target as Node)) {
        setIsOpen(false);
      }
    };
    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, []);

  const filteredOptions = options.filter(
    (opt) =>
      opt.name.toLowerCase().includes(searchTerm.toLowerCase()) ||
      (opt.code && opt.code.toLowerCase().includes(searchTerm.toLowerCase()))
  );

  return (
    <div className="space-y-1.5" ref={dropdownRef}>
      <label className="block text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-secondary)' }}>
        {label} {required && <span style={{ color: 'var(--color-primary)' }}>*</span>}
      </label>

      <div className="relative">
        <button
          type="button"
          disabled={disabled}
          onClick={() => setIsOpen(!isOpen)}
          className={`w-full flex items-center justify-between px-3.5 py-2.5 rounded-xl border text-sm text-left transition-colors ${
            error
              ? 'border-rose-500/50 focus:border-rose-500'
              : 'border-[var(--border-base)] hover:border-[var(--color-primary)]'
          } ${disabled ? 'opacity-50 cursor-not-allowed' : 'cursor-pointer'}`}
          style={{
            background: 'var(--input-bg)',
            color: selectedOption ? 'var(--text-primary)' : 'var(--input-placeholder)',
          }}
        >
          <span className="font-medium">
            {selectedOption ? (
              <span className="flex items-center gap-2">
                <span>{selectedOption.name}</span>
                {selectedOption.code && (
                  <span
                    className="text-xs px-1.5 py-0.5 rounded font-mono"
                    style={{
                      background: 'var(--bg-elevated)',
                      color: 'var(--text-secondary)',
                      border: '1px solid var(--border-base)',
                    }}
                  >
                    {selectedOption.code}
                  </span>
                )}
              </span>
            ) : (
              placeholder
            )}
          </span>
          <div className="flex items-center gap-1" style={{ color: 'var(--text-secondary)' }}>
            {selectedOption && !disabled && (
              <span
                onClick={(e) => {
                  e.stopPropagation();
                  onChange('');
                }}
                className="p-0.5 rounded hover:opacity-80"
              >
                <X className="w-3.5 h-3.5" />
              </span>
            )}
            <ChevronDown className={`w-4 h-4 transition-transform ${isOpen ? 'rotate-180' : ''}`} />
          </div>
        </button>

        {/* Dropdown Menu */}
        {isOpen && (
          <div
            className="absolute top-full left-0 right-0 mt-1.5 z-50 rounded-xl shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150"
            style={{
              background: 'var(--bg-surface)',
              border: '1px solid var(--border-base)',
            }}
          >
            <div
              className="p-2"
              style={{
                borderBottom: '1px solid var(--border-base)',
                background: 'var(--bg-elevated)',
              }}
            >
              <div className="relative">
                <Search className="w-3.5 h-3.5 absolute left-2.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
                <input
                  type="text"
                  placeholder="Search..."
                  value={searchTerm}
                  onChange={(e) => setSearchTerm(e.target.value)}
                  className="w-full pl-8 pr-3 py-1.5 rounded-lg text-xs focus:outline-none"
                  style={{
                    background: 'var(--input-bg)',
                    border: '1px solid var(--border-base)',
                    color: 'var(--text-primary)',
                  }}
                  autoFocus
                />
              </div>
            </div>

            <div className="max-h-56 overflow-y-auto p-1 space-y-0.5">
              {filteredOptions.length === 0 ? (
                <div className="px-3 py-4 text-center text-xs" style={{ color: 'var(--text-muted)' }}>
                  No matching options found.
                </div>
              ) : (
                filteredOptions.map((opt) => (
                  <button
                    key={opt.id}
                    type="button"
                    onClick={() => {
                      onChange(opt.id);
                      setIsOpen(false);
                      setSearchTerm('');
                    }}
                    className="w-full flex items-center justify-between px-3 py-2 rounded-lg text-xs transition-colors"
                    style={
                      opt.id === value
                        ? {
                            background: 'rgba(6, 182, 212, 0.15)',
                            color: 'var(--color-primary)',
                            fontWeight: '600',
                          }
                        : {
                            color: 'var(--text-primary)',
                          }
                    }
                    onMouseEnter={(e) => {
                      if (opt.id !== value) {
                        (e.currentTarget as HTMLElement).style.background = 'var(--bg-elevated)';
                      }
                    }}
                    onMouseLeave={(e) => {
                      if (opt.id !== value) {
                        (e.currentTarget as HTMLElement).style.background = 'transparent';
                      }
                    }}
                  >
                    <div className="flex items-center gap-2 truncate">
                      <span className="truncate">{opt.name}</span>
                      {opt.code && (
                        <span
                          className="text-[10px] px-1.5 py-0.5 rounded font-mono"
                          style={{
                            background: 'var(--bg-elevated)',
                            color: 'var(--text-secondary)',
                            border: '1px solid var(--border-base)',
                          }}
                        >
                          {opt.code}
                        </span>
                      )}
                      {opt.extra && (
                        <span className="text-[10px] truncate" style={{ color: 'var(--text-muted)' }}>({opt.extra})</span>
                      )}
                    </div>
                    {opt.id === value && <Check className="w-3.5 h-3.5 shrink-0" style={{ color: 'var(--color-primary)' }} />}
                  </button>
                ))
              )}
            </div>
          </div>
        )}
      </div>

      {error && <p className="text-xs text-rose-400">{error}</p>}
    </div>
  );
}
