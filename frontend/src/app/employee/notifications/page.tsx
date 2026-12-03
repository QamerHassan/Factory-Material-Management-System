'use client';

import React, { useEffect, useState, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { requestsApi } from '@/lib/requestsApi';
import { Notification } from '@/types/requests';
import { Bell, Check, CheckCheck, Loader2, AlertCircle } from 'lucide-react';

const fmt = (d: string) =>
  new Date(d).toLocaleString('en-US', { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });

export default function NotificationsPage() {
  const [notifications, setNotifications] = useState<Notification[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [markingAll, setMarkingAll] = useState(false);

  const fetch = useCallback(async () => {
    try {
      setLoading(true);
      setError('');
      const result = await requestsApi.getNotifications({ unread: unreadOnly || undefined, page, pageSize: 20 });
      setNotifications(result.items);
      setTotal(result.totalCount);
    } catch (e: any) {
      setError('Failed to load notifications.');
    } finally {
      setLoading(false);
    }
  }, [page, unreadOnly]);

  useEffect(() => { fetch(); }, [fetch]);

  const markRead = async (id: string) => {
    await requestsApi.markNotificationRead(id);
    setNotifications((ns) => ns.map((n) => (n.id === id ? { ...n, isRead: true } : n)));
  };

  const markAll = async () => {
    setMarkingAll(true);
    await requestsApi.markAllNotificationsRead();
    setNotifications((ns) => ns.map((n) => ({ ...n, isRead: true })));
    setMarkingAll(false);
  };

  const hasUnread = notifications.some((n) => !n.isRead);

  return (
    <AppShell allowedRoles={['EMPLOYEE', 'ADMIN', 'MANAGER', 'CHECKER', 'GATE', 'GATE_OPERATOR']} pageTitle="Notifications" pageSubtitle="Your request activity feed">
      <div className="max-w-2xl mx-auto space-y-5">
        {/* Controls */}
        <div className="flex items-center justify-between flex-wrap gap-3">
          <div className="flex items-center gap-3">
            <label className="flex items-center gap-2 text-xs cursor-pointer" style={{ color: 'var(--text-secondary)' }}>
              <input
                type="checkbox"
                checked={unreadOnly}
                onChange={(e) => { setUnreadOnly(e.target.checked); setPage(1); }}
                className="rounded text-cyan-600 focus:ring-cyan-500/30"
              />
              Unread only
            </label>
            <span className="text-xs" style={{ color: 'var(--text-muted)' }}>{total} total</span>
          </div>
          {hasUnread && (
            <button
              onClick={markAll}
              disabled={markingAll}
              className="flex items-center gap-1.5 text-xs font-semibold text-cyan-600 dark:text-cyan-400 hover:opacity-80 transition-colors disabled:opacity-50"
            >
              {markingAll ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <CheckCheck className="w-3.5 h-3.5" />}
              Mark all as read
            </button>
          )}
        </div>

        {/* List */}
        {error ? (
          <div className="p-4 rounded-xl bg-rose-500/10 border border-rose-500/20 text-xs text-rose-600 dark:text-rose-300 flex items-center gap-2">
            <AlertCircle className="w-4 h-4" /> {error}
          </div>
        ) : loading ? (
          <div className="flex items-center justify-center py-16 gap-2 text-sm" style={{ color: 'var(--text-muted)' }}>
            <Loader2 className="w-5 h-5 animate-spin" /> Loading…
          </div>
        ) : notifications.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-20 gap-3" style={{ color: 'var(--text-muted)' }}>
            <Bell className="w-10 h-10 opacity-30" />
            <p className="text-sm font-medium">No notifications</p>
            <p className="text-xs" style={{ color: 'var(--text-muted)' }}>You're all caught up!</p>
          </div>
        ) : (
          <div className="space-y-2">
            {notifications.map((n) => (
              <div
                key={n.id}
                className="flex items-start gap-3 p-4 rounded-2xl border transition-all"
                style={{
                  background: n.isRead ? 'var(--bg-surface)' : 'var(--bg-elevated)',
                  borderColor: n.isRead ? 'var(--border-base)' : 'rgba(6, 182, 212, 0.4)',
                }}
              >
                <div
                  className="w-8 h-8 rounded-xl flex items-center justify-center flex-shrink-0 mt-0.5"
                  style={{
                    background: n.isRead ? 'var(--bg-elevated)' : 'rgba(6, 182, 212, 0.12)',
                    color: n.isRead ? 'var(--text-muted)' : '#0891b2',
                  }}
                >
                  <Bell className="w-4 h-4" />
                </div>
                <div className="flex-1 min-w-0">
                  <p className="text-sm font-semibold" style={{ color: n.isRead ? 'var(--text-secondary)' : 'var(--text-primary)' }}>{n.title}</p>
                  <p className="text-xs mt-0.5" style={{ color: 'var(--text-secondary)' }}>{n.message}</p>
                  <p className="text-[10px] mt-1" style={{ color: 'var(--text-muted)' }}>{fmt(n.createdAt)}</p>
                </div>
                {!n.isRead && (
                  <button
                    onClick={() => markRead(n.id)}
                    className="flex-shrink-0 p-1.5 rounded-lg hover:opacity-80 transition-colors"
                    style={{ color: 'var(--text-muted)' }}
                    title="Mark as read"
                  >
                    <Check className="w-3.5 h-3.5" />
                  </button>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    </AppShell>
  );
}
