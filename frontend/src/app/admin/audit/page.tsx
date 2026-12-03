'use client';

import React, { useEffect, useState, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { reportsApi } from '@/lib/reportsApi';
import { AuditLogItem, AuditLogFilterParams } from '@/types/reports';
import {
  Activity,
  Filter,
  RefreshCw,
  Eye,
  X,
  ChevronLeft,
  ChevronRight,
  ShieldAlert,
  User,
  Database,
} from 'lucide-react';

const formatDateTime = (dateStr: string) => {
  if (!dateStr) return '-';
  const d = new Date(dateStr);
  return d.toLocaleString('en-US', {
    month: 'short', day: 'numeric', year: 'numeric',
    hour: '2-digit', minute: '2-digit', second: '2-digit',
  });
};

const getActionBadgeStyle = (action: string): React.CSSProperties => {
  const act = action.toUpperCase();
  if (act.includes('CREATE') || act.includes('ADD') || act.includes('INSERT'))
    return { background: 'var(--color-success-subtle)', color: 'var(--color-success)', borderColor: 'var(--color-success-border)' };
  if (act.includes('UPDATE') || act.includes('EDIT') || act.includes('MODIFY'))
    return { background: 'var(--color-info-subtle)', color: 'var(--color-info)', borderColor: 'var(--color-info-border)' };
  if (act.includes('DELETE') || act.includes('REMOVE') || act.includes('REJECT'))
    return { background: 'var(--color-danger-subtle)', color: 'var(--color-danger)', borderColor: 'var(--color-danger-border)' };
  if (act.includes('RECONCILE') || act.includes('ADJUST'))
    return { background: 'var(--color-warning-subtle)', color: 'var(--color-warning)', borderColor: 'var(--color-warning-border)' };
  return { background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' };
};

const formatJson = (jsonString: string | null) => {
  if (!jsonString) return null;
  try {
    const obj = JSON.parse(jsonString);
    return JSON.stringify(obj, null, 2);
  } catch {
    return jsonString;
  }
};

export default function AdminAuditLogPage() {
  const [logs, setLogs] = useState<AuditLogItem[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [actionOptions, setActionOptions] = useState<string[]>([]);
  const [entityOptions, setEntityOptions] = useState<string[]>([]);

  const [selectedAction, setSelectedAction] = useState('');
  const [selectedEntity, setSelectedEntity] = useState('');
  const [dateFrom, setDateFrom] = useState('');
  const [dateTo, setDateTo] = useState('');

  const [inspectLog, setInspectLog] = useState<AuditLogItem | null>(null);

  const loadFilterOptions = async () => {
    try {
      const [acts, entities] = await Promise.all([
        reportsApi.getDistinctActions().catch(() => []),
        reportsApi.getDistinctEntityNames().catch(() => []),
      ]);
      setActionOptions(acts || []);
      setEntityOptions(entities || []);
    } catch { /* ignore */ }
  };

  const fetchLogs = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const params: AuditLogFilterParams = {
        page, pageSize,
        action: selectedAction || undefined,
        entityName: selectedEntity || undefined,
        from: dateFrom ? new Date(dateFrom).toISOString() : undefined,
        to: dateTo ? new Date(dateTo).toISOString() : undefined,
      };
      const res = await reportsApi.getAuditLogs(params);
      setLogs(res.items || []);
      setTotalCount(res.totalCount || 0);
    } catch (err: any) {
      setError(err?.response?.data?.message || 'Failed to retrieve audit log records.');
    } finally {
      setLoading(false);
    }
  }, [page, pageSize, selectedAction, selectedEntity, dateFrom, dateTo]);

  useEffect(() => { loadFilterOptions(); }, []);
  useEffect(() => { fetchLogs(); }, [fetchLogs]);

  const handleResetFilters = () => {
    setSelectedAction('');
    setSelectedEntity('');
    setDateFrom('');
    setDateTo('');
    setPage(1);
  };

  const totalPages = Math.ceil(totalCount / pageSize) || 1;

  const inputStyle: React.CSSProperties = {
    background: 'var(--input-bg)',
    border: '1px solid var(--input-border)',
    color: 'var(--input-text)',
  };

  return (
    <AppShell
      allowedRoles={['ADMIN']}
      pageTitle="System Audit Logs"
      pageSubtitle="Comprehensive immutable trail of state changes, authentication events, and administrative operations"
    >
      <div className="space-y-6">
        {/* Filter Bar */}
        <div
          className="rounded-2xl p-5 shadow-xl space-y-4"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          <div
            className="flex items-center justify-between flex-wrap gap-3 pb-3"
            style={{ borderBottom: '1px solid var(--border-base)' }}
          >
            <div className="flex items-center gap-2">
              <Filter className="w-4 h-4" style={{ color: 'var(--color-info)' }} />
              <h2 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Filter Audit Trail</h2>
            </div>
            <div className="flex items-center gap-2">
              <button
                onClick={handleResetFilters}
                className="px-3 py-1.5 text-xs rounded-lg transition-colors"
                style={{ color: 'var(--text-muted)', border: '1px solid var(--border-base)' }}
              >
                Reset Filters
              </button>
              <button
                onClick={() => fetchLogs()}
                disabled={loading}
                className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-lg transition-colors disabled:opacity-50"
                style={{
                  color: 'var(--color-info)',
                  background: 'var(--color-info-subtle)',
                  border: '1px solid var(--color-info-border)',
                }}
              >
                <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin' : ''}`} />
                Refresh
              </button>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-4">
            <div>
              <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>Action</label>
              <select
                value={selectedAction}
                onChange={(e) => { setSelectedAction(e.target.value); setPage(1); }}
                className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none"
                style={inputStyle}
              >
                <option value="">All Actions</option>
                {actionOptions.map((act) => <option key={act} value={act}>{act}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>Entity / Resource</label>
              <select
                value={selectedEntity}
                onChange={(e) => { setSelectedEntity(e.target.value); setPage(1); }}
                className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none"
                style={inputStyle}
              >
                <option value="">All Entities</option>
                {entityOptions.map((ent) => <option key={ent} value={ent}>{ent}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>From Date</label>
              <input
                type="date"
                value={dateFrom}
                onChange={(e) => { setDateFrom(e.target.value); setPage(1); }}
                className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none"
                style={inputStyle}
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1.5" style={{ color: 'var(--text-muted)' }}>To Date</label>
              <input
                type="date"
                value={dateTo}
                onChange={(e) => { setDateTo(e.target.value); setPage(1); }}
                className="w-full rounded-xl px-3 py-2 text-xs focus:outline-none"
                style={inputStyle}
              />
            </div>
          </div>
        </div>

        {/* Content Table */}
        <div
          className="rounded-2xl overflow-hidden shadow-xl"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          {error && (
            <div
              className="p-4 m-4 rounded-xl text-xs flex items-center gap-2"
              style={{ background: 'var(--color-danger-subtle)', border: '1px solid var(--color-danger-border)', color: 'var(--color-danger)' }}
            >
              <ShieldAlert className="w-4 h-4 flex-shrink-0" />
              <span>{error}</span>
            </div>
          )}

          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-xs">
              <thead>
                <tr
                  className="font-semibold uppercase tracking-wider text-[11px]"
                  style={{ background: 'var(--bg-elevated)', borderBottom: '1px solid var(--border-base)', color: 'var(--text-muted)' }}
                >
                  <th className="py-3 px-4">Timestamp</th>
                  <th className="py-3 px-4">Action</th>
                  <th className="py-3 px-4">Entity</th>
                  <th className="py-3 px-4">Entity ID</th>
                  <th className="py-3 px-4">Performed By</th>
                  <th className="py-3 px-4">IP Address</th>
                  <th className="py-3 px-4 text-right">Details</th>
                </tr>
              </thead>
              <tbody style={{ color: 'var(--text-secondary)' }}>
                {loading ? (
                  <tr>
                    <td colSpan={7} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>
                      <div className="inline-flex items-center gap-2 text-xs">
                        <RefreshCw className="w-4 h-4 animate-spin" style={{ color: 'var(--color-info)' }} />
                        Loading audit logs...
                      </div>
                    </td>
                  </tr>
                ) : logs.length === 0 ? (
                  <tr>
                    <td colSpan={7} className="py-16 text-center" style={{ color: 'var(--text-muted)' }}>
                      <div className="max-w-xs mx-auto space-y-2">
                        <Activity className="w-8 h-8 mx-auto opacity-30" style={{ color: 'var(--color-info)' }} />
                        <p className="font-medium" style={{ color: 'var(--text-secondary)' }}>No audit logs found</p>
                        <p className="text-[11px]" style={{ color: 'var(--text-muted)' }}>Try adjusting your filters or date range.</p>
                      </div>
                    </td>
                  </tr>
                ) : (
                  logs.map((log) => (
                    <tr
                      key={log.id}
                      className="transition-colors"
                      style={{ borderBottom: '1px solid var(--border-base)' }}
                    >
                      <td className="py-3 px-4 whitespace-nowrap font-mono text-[11px]" style={{ color: 'var(--text-muted)' }}>
                        {formatDateTime(log.createdAt)}
                      </td>
                      <td className="py-3 px-4 whitespace-nowrap">
                        <span
                          className="inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-bold tracking-wide uppercase border"
                          style={getActionBadgeStyle(log.action)}
                        >
                          {log.action}
                        </span>
                      </td>
                      <td className="py-3 px-4 whitespace-nowrap">
                        <span
                          className="font-medium px-2 py-0.5 rounded"
                          style={{
                            background: 'var(--bg-elevated)',
                            color: 'var(--text-primary)',
                            border: '1px solid var(--border-base)',
                          }}
                        >
                          {log.entityName}
                        </span>
                      </td>
                      <td className="py-3 px-4 whitespace-nowrap font-mono text-[11px]" style={{ color: 'var(--text-muted)' }}>
                        {log.entityId ? (
                          <span title={log.entityId}>{log.entityId.substring(0, 8)}…</span>
                        ) : (
                          <span style={{ color: 'var(--text-muted)', opacity: 0.5 }}>-</span>
                        )}
                      </td>
                      <td className="py-3 px-4 whitespace-nowrap">
                        <div className="flex items-center gap-1.5">
                          <User className="w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
                          <span style={{ color: 'var(--text-secondary)' }}>{log.userName || 'System / Service'}</span>
                        </div>
                      </td>
                      <td className="py-3 px-4 whitespace-nowrap font-mono text-[11px]" style={{ color: 'var(--text-muted)' }}>
                        {log.ipAddress || '-'}
                      </td>
                      <td className="py-3 px-4 whitespace-nowrap text-right">
                        {(log.oldValues || log.newValues) ? (
                          <button
                            onClick={() => setInspectLog(log)}
                            className="inline-flex items-center gap-1 px-2.5 py-1 text-[11px] font-medium rounded-lg transition-all shadow-sm"
                            style={{
                              color: 'var(--color-info)',
                              border: '1px solid var(--color-info-border)',
                              background: 'var(--color-info-subtle)',
                            }}
                            title="Inspect diff payload"
                          >
                            <Eye className="w-3.5 h-3.5" />
                            View
                          </button>
                        ) : (
                          <span className="text-[11px]" style={{ color: 'var(--text-muted)', opacity: 0.5 }}>-</span>
                        )}
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>

          {/* Pagination Footer */}
          <div
            className="p-4 flex items-center justify-between flex-wrap gap-4 text-xs"
            style={{
              background: 'var(--bg-elevated)',
              borderTop: '1px solid var(--border-base)',
              color: 'var(--text-muted)',
            }}
          >
            <div className="flex items-center gap-3">
              <span>
                Total <strong style={{ color: 'var(--text-primary)' }}>{totalCount}</strong> events recorded
              </span>
              <span style={{ color: 'var(--border-base)' }}>|</span>
              <div className="flex items-center gap-1.5">
                <span>Per page:</span>
                <select
                  value={pageSize}
                  onChange={(e) => { setPageSize(Number(e.target.value)); setPage(1); }}
                  className="rounded px-2 py-0.5 text-xs focus:outline-none"
                  style={inputStyle}
                >
                  <option value={10}>10</option>
                  <option value={25}>25</option>
                  <option value={50}>50</option>
                  <option value={100}>100</option>
                </select>
              </div>
            </div>

            <div className="flex items-center gap-2">
              <span style={{ color: 'var(--text-muted)' }}>Page {page} of {totalPages}</span>
              <div className="flex items-center gap-1">
                <button
                  onClick={() => setPage((p) => Math.max(1, p - 1))}
                  disabled={page <= 1 || loading}
                  className="p-1 rounded-lg transition-colors disabled:opacity-40"
                  style={{ border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}
                >
                  <ChevronLeft className="w-4 h-4" />
                </button>
                <button
                  onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                  disabled={page >= totalPages || loading}
                  className="p-1 rounded-lg transition-colors disabled:opacity-40"
                  style={{ border: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}
                >
                  <ChevronRight className="w-4 h-4" />
                </button>
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Inspector Modal */}
      {inspectLog && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm">
          <div
            className="max-w-3xl w-full max-h-[85vh] flex flex-col rounded-3xl shadow-2xl overflow-hidden"
            style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
          >
            {/* Modal Header */}
            <div
              className="p-5 flex items-center justify-between"
              style={{ borderBottom: '1px solid var(--border-base)', background: 'var(--bg-elevated)' }}
            >
              <div className="flex items-center gap-3">
                <div
                  className="w-9 h-9 rounded-xl flex items-center justify-center"
                  style={{
                    background: 'var(--color-info-subtle)',
                    border: '1px solid var(--color-info-border)',
                    color: 'var(--color-info)',
                  }}
                >
                  <Database className="w-4 h-4" />
                </div>
                <div>
                  <h3 className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>Audit Event Details</h3>
                  <p className="text-xs font-mono" style={{ color: 'var(--text-muted)' }}>ID: {inspectLog.id}</p>
                </div>
              </div>
              <button
                onClick={() => setInspectLog(null)}
                className="p-1.5 rounded-xl transition-colors"
                style={{ color: 'var(--text-muted)' }}
              >
                <X className="w-5 h-5" />
              </button>
            </div>

            {/* Event Metadata Banner */}
            <div
              className="grid grid-cols-2 sm:grid-cols-4 gap-3 p-4 text-xs"
              style={{ background: 'var(--bg-elevated)', borderBottom: '1px solid var(--border-base)' }}
            >
              {[
                { label: 'Action', value: inspectLog.action, highlight: false },
                { label: 'Entity', value: inspectLog.entityName, highlight: true },
                { label: 'User', value: inspectLog.userName || 'System', highlight: false },
                { label: 'IP Address', value: inspectLog.ipAddress || '-', mono: true },
              ].map(({ label, value, highlight, mono }) => (
                <div key={label}>
                  <span className="text-[10px] uppercase font-semibold" style={{ color: 'var(--text-muted)' }}>{label}</span>
                  <p
                    className={`font-semibold mt-0.5 ${mono ? 'font-mono' : ''}`}
                    style={{ color: highlight ? 'var(--color-info)' : 'var(--text-primary)' }}
                  >
                    {value}
                  </p>
                </div>
              ))}
            </div>

            {/* Modal Body */}
            <div className="p-5 overflow-y-auto space-y-4 flex-1">
              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <div className="space-y-1.5">
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>
                      Old Values (Before)
                    </span>
                    {!inspectLog.oldValues && (
                      <span className="text-[10px] italic" style={{ color: 'var(--text-muted)' }}>None / Initial Create</span>
                    )}
                  </div>
                  <pre
                    className="p-3 rounded-xl text-xs font-mono overflow-x-auto max-h-72 select-text leading-relaxed"
                    style={{
                      background: 'var(--bg-elevated)',
                      border: '1px solid var(--border-base)',
                      color: 'var(--color-danger)',
                    }}
                  >
                    {formatJson(inspectLog.oldValues) || '// No prior state'}
                  </pre>
                </div>

                <div className="space-y-1.5">
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>
                      New Values (After)
                    </span>
                    {!inspectLog.newValues && (
                      <span className="text-[10px] italic" style={{ color: 'var(--text-muted)' }}>None / Deletion</span>
                    )}
                  </div>
                  <pre
                    className="p-3 rounded-xl text-xs font-mono overflow-x-auto max-h-72 select-text leading-relaxed"
                    style={{
                      background: 'var(--bg-elevated)',
                      border: '1px solid var(--border-base)',
                      color: 'var(--color-success)',
                    }}
                  >
                    {formatJson(inspectLog.newValues) || '// No resulting state'}
                  </pre>
                </div>
              </div>
            </div>

            {/* Modal Footer */}
            <div
              className="p-4 flex justify-end"
              style={{ borderTop: '1px solid var(--border-base)', background: 'var(--bg-elevated)' }}
            >
              <button
                onClick={() => setInspectLog(null)}
                className="px-4 py-1.5 text-xs font-semibold rounded-xl transition-colors"
                style={{
                  background: 'var(--bg-surface)',
                  color: 'var(--text-secondary)',
                  border: '1px solid var(--border-base)',
                }}
              >
                Close
              </button>
            </div>
          </div>
        </div>
      )}
    </AppShell>
  );
}
