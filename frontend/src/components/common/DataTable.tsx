import React from 'react';
import {
  ChevronLeft,
  ChevronRight,
  ArrowUpDown,
  ArrowUp,
  ArrowDown,
  Layers,
} from 'lucide-react';

export interface Column<T> {
  header: string;
  key: string;
  sortable?: boolean;
  sortKey?: string;
  className?: string;
  render?: (item: T) => React.ReactNode;
}

interface DataTableProps<T> {
  columns: Column<T>[];
  data: T[];
  isLoading: boolean;
  totalCount: number;
  page: number;
  pageSize: number;
  sortBy?: string;
  sortDescending?: boolean;
  emptyMessage?: string;
  onPageChange: (newPage: number) => void;
  onSortChange?: (sortKey: string) => void;
  renderMobileCard?: (item: T) => React.ReactNode;
}

export function DataTable<T extends { id: string | number }>({
  columns,
  data,
  isLoading,
  totalCount,
  page,
  pageSize,
  sortBy,
  sortDescending,
  emptyMessage = 'No records found.',
  onPageChange,
  onSortChange,
  renderMobileCard,
}: DataTableProps<T>) {
  const totalPages = Math.max(1, Math.ceil(totalCount / (pageSize || 10)));
  const startIndex = (page - 1) * pageSize + 1;
  const endIndex = Math.min(page * pageSize, totalCount);

  const handleSort = (col: Column<T>) => {
    if (!col.sortable || !onSortChange) return;
    const key = col.sortKey || col.key;
    onSortChange(key);
  };

  return (
    <div className="space-y-4">
      {/* Desktop Table View */}
      <div
        className="hidden md:block overflow-hidden rounded-2xl shadow-sm"
        style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
      >
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead
              className="text-[11px] font-bold uppercase tracking-wider sticky top-0"
              style={{
                background: 'var(--bg-elevated)',
                borderBottom: '1px solid var(--border-base)',
                color: 'var(--text-secondary)',
              }}
            >
              <tr>
                {columns.map((col) => {
                  const isCurrentSort =
                    sortBy?.toLowerCase() === (col.sortKey || col.key).toLowerCase();
                  return (
                    <th
                      key={col.key}
                      onClick={() => handleSort(col)}
                      className={`px-5 py-4 ${col.className || ''} ${
                        col.sortable ? 'cursor-pointer select-none group' : ''
                      }`}
                    >
                      <div className="flex items-center gap-1.5">
                        <span style={{ color: 'var(--text-secondary)' }}>{col.header}</span>
                        {col.sortable && (
                          <span style={{ color: 'var(--text-muted)' }}>
                            {isCurrentSort ? (
                              sortDescending ? (
                                <ArrowDown className="w-3.5 h-3.5" style={{ color: 'var(--color-primary)' }} />
                              ) : (
                                <ArrowUp className="w-3.5 h-3.5" style={{ color: 'var(--color-primary)' }} />
                              )
                            ) : (
                              <ArrowUpDown className="w-3.5 h-3.5 opacity-40 group-hover:opacity-100" />
                            )}
                          </span>
                        )}
                      </div>
                    </th>
                  );
                })}
              </tr>
            </thead>

            <tbody style={{ borderColor: 'var(--border-base)' }}>
              {isLoading ? (
                Array.from({ length: 5 }).map((_, rowIndex) => (
                  <tr key={rowIndex} className="animate-pulse" style={{ borderBottom: '1px solid var(--border-base)' }}>
                    {columns.map((col, colIndex) => (
                      <td key={colIndex} className="px-5 py-4">
                        <div
                          className="h-4 rounded-md w-3/4"
                          style={{ background: 'var(--bg-elevated)' }}
                        />
                      </td>
                    ))}
                  </tr>
                ))
              ) : data.length === 0 ? (
                <tr>
                  <td colSpan={columns.length} className="px-5 py-16 text-center" style={{ color: 'var(--text-muted)' }}>
                    <div className="flex flex-col items-center gap-2">
                      <div
                        className="p-3 rounded-full"
                        style={{ background: 'var(--bg-elevated)', color: 'var(--text-muted)' }}
                      >
                        <Layers className="w-6 h-6" />
                      </div>
                      <span className="text-sm font-medium">{emptyMessage}</span>
                    </div>
                  </td>
                </tr>
              ) : (
                data.map((item, idx) => (
                  <tr
                    key={item.id}
                    className="transition-colors group"
                    style={{
                      borderBottom: '1px solid var(--border-base)',
                      background: idx % 2 === 1 ? 'var(--bg-base)' : 'var(--bg-surface)',
                      color: 'var(--text-primary)',
                    }}
                    onMouseEnter={(e) => {
                      (e.currentTarget as HTMLElement).style.backgroundColor = 'var(--bg-elevated)';
                    }}
                    onMouseLeave={(e) => {
                      (e.currentTarget as HTMLElement).style.backgroundColor =
                        idx % 2 === 1 ? 'var(--bg-base)' : 'var(--bg-surface)';
                    }}
                  >
                    {columns.map((col) => (
                      <td key={col.key} className={`px-5 py-4 ${col.className || ''}`}>
                        {col.render
                          ? col.render(item)
                          : ((item as Record<string, unknown>)[col.key] as React.ReactNode) ?? (
                              <span style={{ color: 'var(--text-muted)' }}>—</span>
                            )}
                      </td>
                    ))}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Mobile Card View */}
      <div className="md:hidden space-y-3">
        {isLoading ? (
          Array.from({ length: 3 }).map((_, i) => (
            <div
              key={i}
              className="p-4 rounded-xl animate-pulse space-y-3"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
            >
              <div className="h-5 rounded w-1/2" style={{ background: 'var(--bg-elevated)' }} />
              <div className="h-4 rounded w-3/4" style={{ background: 'var(--bg-elevated)' }} />
              <div className="h-4 rounded w-1/3" style={{ background: 'var(--bg-elevated)' }} />
            </div>
          ))
        ) : data.length === 0 ? (
          <div
            className="p-8 text-center rounded-xl"
            style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-muted)' }}
          >
            <Layers className="w-8 h-8 mx-auto mb-2 opacity-50" />
            <p className="text-sm">{emptyMessage}</p>
          </div>
        ) : renderMobileCard ? (
          data.map((item) => <div key={item.id}>{renderMobileCard(item)}</div>)
        ) : (
          data.map((item) => (
            <div
              key={item.id}
              className="p-4 rounded-xl space-y-2 text-sm"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
            >
              {columns.map((col) => (
                <div key={col.key} className="flex justify-between items-center py-1">
                  <span className="text-xs uppercase font-bold" style={{ color: 'var(--text-muted)' }}>{col.header}</span>
                  <div className="text-right" style={{ color: 'var(--text-primary)' }}>
                    {col.render
                      ? col.render(item)
                      : ((item as Record<string, unknown>)[col.key] as React.ReactNode) ?? '—'}
                  </div>
                </div>
              ))}
            </div>
          ))
        )}
      </div>

      {/* Pagination Footer */}
      <div className="flex flex-col sm:flex-row items-center justify-between gap-4 px-2 py-3">
        <div className="text-xs" style={{ color: 'var(--text-secondary)' }}>
          Showing <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{totalCount > 0 ? startIndex : 0}</span> to{' '}
          <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{endIndex}</span> of{' '}
          <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{totalCount}</span> entries
        </div>

        <div className="flex items-center gap-1.5">
          <button
            type="button"
            onClick={() => onPageChange(page - 1)}
            disabled={page <= 1 || isLoading}
            className="p-2 rounded-xl transition-colors disabled:opacity-30 disabled:cursor-not-allowed"
            style={{
              background: 'var(--bg-surface)',
              border: '1px solid var(--border-base)',
              color: 'var(--text-secondary)',
            }}
          >
            <ChevronLeft className="w-4 h-4" />
          </button>

          <span
            className="text-xs font-semibold px-3 py-1.5 rounded-lg font-mono"
            style={{
              background: 'var(--bg-elevated)',
              border: '1px solid var(--border-base)',
              color: 'var(--color-primary)',
            }}
          >
            {page} / {totalPages}
          </span>

          <button
            type="button"
            onClick={() => onPageChange(page + 1)}
            disabled={page >= totalPages || isLoading}
            className="p-2 rounded-xl transition-colors disabled:opacity-30 disabled:cursor-not-allowed"
            style={{
              background: 'var(--bg-surface)',
              border: '1px solid var(--border-base)',
              color: 'var(--text-secondary)',
            }}
          >
            <ChevronRight className="w-4 h-4" />
          </button>
        </div>
      </div>
    </div>
  );
}
