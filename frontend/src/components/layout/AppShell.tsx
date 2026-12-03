'use client';

import React, { useState, useEffect } from 'react';
import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';
import { useAuth } from '@/contexts/AuthContext';
import { getHomeRouteForRole } from '@/lib/navigation';
import { requestsApi } from '@/lib/requestsApi';
import { ThemeToggle } from '@/components/common/ThemeToggle';
import {
  Factory,
  LayoutDashboard,
  Boxes,
  ShieldAlert,
  ClipboardCheck,
  CheckCircle,
  QrCode,
  LogOut,
  Bell,
  Menu,
  X,
  FilePlus2,
  FileText,
  Activity,
  Layers,
  ChevronRight,
  ShieldCheck,
  UserCheck,
  Building2,
  Truck,
  Ruler,
  ArrowDownToLine,
  ArrowUpFromLine,
  ClipboardList,
  ListChecks,
  History,
  Warehouse,
  BarChart3,
  Brain,
  Users,
  ScrollText,
} from 'lucide-react';

interface AppShellProps {
  children: React.ReactNode;
  allowedRoles?: string[];
  requiredRole?: string;
  pageTitle?: string;
  pageSubtitle?: string;
}

/** Returns the notifications route for any role */
function getNotifRoute(role: string): string {
  switch (role.toUpperCase()) {
    case 'ADMIN':        return '/admin/notifications';
    case 'CHECKER':      return '/checker/notifications';
    case 'MANAGER':      return '/manager/notifications';
    case 'GATE_OPERATOR':
    case 'GATE':         return '/gate/notifications';
    case 'PRODUCTION':   return '/employee/notifications';
    default:             return '/employee/notifications';
  }
}

export function AppShell({
  children,
  allowedRoles,
  requiredRole,
  pageTitle,
  pageSubtitle,
}: AppShellProps) {
  const effectiveAllowedRoles = allowedRoles ?? (requiredRole ? [requiredRole] : undefined);
  const { user, isAuthenticated, isLoading, logout } = useAuth();
  const router = useRouter();
  const pathname = usePathname();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [unreadCount, setUnreadCount] = useState(0);

  useEffect(() => {
    if (!isAuthenticated) return;
    const fetchCount = () => requestsApi.getUnreadCount().then(setUnreadCount).catch(() => {});
    fetchCount();
    const interval = setInterval(fetchCount, 30000);
    return () => clearInterval(interval);
  }, [isAuthenticated]);

  useEffect(() => {
    if (!isLoading && !isAuthenticated) {
      router.replace('/login');
    }
  }, [isLoading, isAuthenticated, router]);

  if (isLoading) {
    return (
      <div className="min-h-screen flex items-center justify-center" style={{ background: 'var(--bg-base)', color: 'var(--text-secondary)' }}>
        <div className="flex flex-col items-center gap-3">
          <div className="w-8 h-8 border-2 border-[var(--color-primary)] border-t-transparent rounded-full animate-spin" />
          <p className="text-sm">Verifying session…</p>
        </div>
      </div>
    );
  }

  if (!user) return null;

  // Role guard
  if (effectiveAllowedRoles && effectiveAllowedRoles.length > 0) {
    const userRole = user.role.toUpperCase();
    const authorized = effectiveAllowedRoles.map((r) => r.toUpperCase()).includes(userRole);

    if (!authorized) {
      return (
        <div className="min-h-screen flex items-center justify-center p-6" style={{ background: 'var(--bg-base)' }}>
          <div
            className="max-w-md w-full p-8 rounded-2xl text-center"
            style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
          >
            <div className="w-12 h-12 mx-auto mb-4 rounded-full flex items-center justify-center"
              style={{ background: 'rgba(244,63,94,0.1)', color: 'var(--color-danger)' }}>
              <ShieldAlert className="w-6 h-6" />
            </div>
            <h2 className="text-xl font-bold mb-2" style={{ color: 'var(--text-primary)' }}>Access Restricted</h2>
            <p className="text-sm mb-6" style={{ color: 'var(--text-secondary)' }}>
              Your role <span className="font-semibold" style={{ color: 'var(--color-danger)' }}>[{user.role}]</span> is not authorized to view this area.
            </p>
            <Link
              href={getHomeRouteForRole(user.role)}
              className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl font-semibold text-sm transition-colors"
              style={{ background: 'var(--color-primary)', color: 'var(--color-primary-fg)' }}
            >
              <span>Return to My Dashboard</span>
              <ChevronRight className="w-4 h-4" />
            </Link>
          </div>
        </div>
      );
    }
  }

  const getNavLinks = () => {
    const role = user.role.toUpperCase();
    switch (role) {
      case 'ADMIN':
        return [
          { name: 'Dashboard',             href: '/admin',                      icon: LayoutDashboard },
          { name: 'User Management',       href: '/admin/users',                icon: Users },
          { name: 'Reports & Analytics',   href: '/admin/reports',              icon: BarChart3 },
          { name: 'AI Insights & Forecast',href: '/admin/ai',                   icon: Brain },
          { name: 'Inventory & Stock',     href: '/admin/inventory',            icon: Warehouse },
          { name: 'Global Ledger',         href: '/admin/inventory/ledger',     icon: FileText },
          { name: 'Reconciliation',        href: '/admin/inventory/reconcile',  icon: ShieldCheck },
          { name: 'Materials',             href: '/admin/materials',            icon: Boxes },
          { name: 'Recipes (BOM)',         href: '/admin/recipes',              icon: ScrollText },
          { name: 'Categories',            href: '/admin/categories',           icon: Layers },
          { name: 'Units of Measure',      href: '/admin/units',               icon: Ruler },
          { name: 'Suppliers',             href: '/admin/suppliers',            icon: Building2 },
          { name: 'Vehicles',             href: '/admin/vehicles',             icon: Truck },
          { name: 'Drivers',              href: '/admin/drivers',              icon: UserCheck },
          { name: 'All Requests',         href: '/admin/requests',             icon: ClipboardList },
          { name: 'Audit & Transactions', href: '/admin/audit',                icon: Activity },
          { name: 'Notifications',        href: '/admin/notifications',        icon: Bell },
        ];
      case 'PRODUCTION':
        return [
          { name: 'Recipes & Scaling', href: '/admin/recipes',               icon: ScrollText },
          { name: 'Stock Levels',      href: '/employee/stock',              icon: Warehouse },
          { name: 'Notifications',     href: '/employee/notifications',      icon: Bell },
        ];
      case 'EMPLOYEE':
        return [
          { name: 'Dashboard',       href: '/employee',                    icon: LayoutDashboard },
          { name: 'Stock Catalog',   href: '/employee/stock',              icon: Warehouse },
          { name: 'New IN Request',  href: '/employee/requests/new?type=IN',  icon: ArrowDownToLine },
          { name: 'New OUT Request', href: '/employee/requests/new?type=OUT', icon: ArrowUpFromLine },
          { name: 'My Requests',    href: '/employee/requests',           icon: ClipboardList },
          { name: 'Notifications',  href: '/employee/notifications',      icon: Bell },
        ];
      case 'CHECKER':
        return [
          { name: 'Dashboard',      href: '/checker',               icon: LayoutDashboard },
          { name: 'Stock Levels',   href: '/checker/stock',         icon: Warehouse },
          { name: 'Pending Checks', href: '/checker/pending',       icon: ClipboardCheck },
          { name: 'My Inspections', href: '/checker/history',       icon: History },
          { name: 'Notifications',  href: '/checker/notifications', icon: Bell },
        ];
      case 'MANAGER':
        return [
          { name: 'Dashboard',              href: '/manager',                    icon: LayoutDashboard },
          { name: 'Reports & Analytics',    href: '/manager/reports',            icon: BarChart3 },
          { name: 'AI Insights & Forecast', href: '/admin/ai',                   icon: Brain },
          { name: 'Inventory & Stock',      href: '/manager/inventory',          icon: Warehouse },
          { name: 'Global Ledger',          href: '/manager/inventory/ledger',   icon: FileText },
          { name: 'Pending Approvals',      href: '/manager/pending',            icon: CheckCircle },
          { name: 'Approval History',       href: '/manager/history',            icon: History },
          { name: 'All Requests',           href: '/manager/requests',           icon: ListChecks },
          { name: 'Notifications',          href: '/manager/notifications',      icon: Bell },
        ];
      case 'GATE_OPERATOR':
      case 'GATE':
        return [
          { name: 'Gate Dashboard',      href: '/gate',                 icon: LayoutDashboard },
          { name: 'Stock Levels',        href: '/gate/stock',           icon: Warehouse },
          { name: 'Scan QR Code',        href: '/gate/scan',            icon: QrCode },
          { name: 'Manual Verification', href: '/gate/lookup',          icon: Layers },
          { name: 'Notifications',       href: '/gate/notifications',   icon: Bell },
        ];
      default:
        return [{ name: 'Home', href: '/', icon: LayoutDashboard }];
    }
  };

  const navLinks = getNavLinks();
  const notifRoute = getNotifRoute(user.role);

  const getRoleBadgeStyle = (role: string): React.CSSProperties => {
    const map: Record<string, { bg: string; color: string; border: string }> = {
      ADMIN:        { bg: 'rgba(244,63,94,0.1)',   color: '#f43f5e', border: 'rgba(244,63,94,0.3)' },
      EMPLOYEE:     { bg: 'rgba(59,130,246,0.1)',  color: '#3b82f6', border: 'rgba(59,130,246,0.3)' },
      CHECKER:      { bg: 'rgba(245,158,11,0.1)', color: '#f59e0b', border: 'rgba(245,158,11,0.3)' },
      MANAGER:      { bg: 'rgba(16,185,129,0.1)', color: '#10b981', border: 'rgba(16,185,129,0.3)' },
      GATE_OPERATOR:{ bg: 'rgba(139,92,246,0.1)', color: '#8b5cf6', border: 'rgba(139,92,246,0.3)' },
      GATE:         { bg: 'rgba(139,92,246,0.1)', color: '#8b5cf6', border: 'rgba(139,92,246,0.3)' },
      PRODUCTION:   { bg: 'rgba(236,72,153,0.1)', color: '#ec4899', border: 'rgba(236,72,153,0.3)' },
    };
    const s = map[role.toUpperCase()] ?? { bg: 'var(--bg-elevated)', color: 'var(--text-secondary)', border: 'var(--border-base)' };
    return { background: s.bg, color: s.color, border: `1px solid ${s.border}` };
  };

  const NavItem = ({ item }: { item: { name: string; href: string; icon: React.ElementType } }) => {
    const Icon = item.icon;
    const isActive = pathname === item.href;
    return (
      <Link
        key={item.href}
        href={item.href}
        className="flex items-center gap-3 px-3 py-2.5 rounded-xl text-xs font-medium transition-all"
        style={
          isActive
            ? { background: 'rgba(6,182,212,0.1)', color: 'var(--color-primary)', border: '1px solid rgba(6,182,212,0.2)' }
            : { color: 'var(--text-muted)', border: '1px solid transparent' }
        }
        onMouseEnter={(e) => { if (!isActive) { (e.currentTarget as HTMLElement).style.color = 'var(--text-primary)'; (e.currentTarget as HTMLElement).style.background = 'var(--bg-elevated)'; } }}
        onMouseLeave={(e) => { if (!isActive) { (e.currentTarget as HTMLElement).style.color = 'var(--text-muted)'; (e.currentTarget as HTMLElement).style.background = 'transparent'; } }}
      >
        <Icon className="w-4 h-4 flex-shrink-0" />
        <span>{item.name}</span>
      </Link>
    );
  };

  return (
    <div className="min-h-screen flex" style={{ background: 'var(--bg-base)', color: 'var(--text-primary)' }}>
      {/* Desktop Sidebar */}
      <aside
        className="hidden lg:flex flex-col w-64 shrink-0"
        style={{ borderRight: '1px solid var(--border-base)', background: 'var(--bg-surface)' }}
      >
        {/* Brand */}
        <div className="h-16 flex items-center gap-3 px-6" style={{ borderBottom: '1px solid var(--border-base)' }}>
          <div className="p-2 rounded-xl" style={{ background: 'rgba(6,182,212,0.1)', border: '1px solid rgba(6,182,212,0.2)' }}>
            <Factory className="w-5 h-5" style={{ color: 'var(--color-primary)' }} />
          </div>
          <div className="flex flex-col">
            <span className="font-extrabold text-sm tracking-tight" style={{ color: 'var(--text-primary)' }}>
              Factory <span style={{ color: 'var(--color-primary)' }}>MMS</span>
            </span>
            <span className="text-[10px] font-mono tracking-wider" style={{ color: 'var(--text-muted)' }}>SMART SYSTEM</span>
          </div>
        </div>

        {/* User Card */}
        <div className="p-4 mx-3 my-4 rounded-2xl" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
          <div className="flex items-center gap-3 mb-2">
            <div className="w-9 h-9 rounded-xl flex items-center justify-center font-bold text-xs"
              style={{ background: 'rgba(6,182,212,0.15)', border: '1px solid rgba(6,182,212,0.2)', color: 'var(--color-primary)' }}>
              {user.fullName ? user.fullName[0].toUpperCase() : 'U'}
            </div>
            <div className="flex-1 min-w-0">
              <div className="text-xs font-semibold truncate" style={{ color: 'var(--text-primary)' }}>{user.fullName || user.username}</div>
              <div className="text-[11px] truncate" style={{ color: 'var(--text-secondary)' }}>@{user.username}</div>
            </div>
          </div>
          <div className="flex items-center justify-between pt-2" style={{ borderTop: '1px solid var(--border-base)' }}>
            <span className="text-[10px] font-bold px-2 py-0.5 rounded-full uppercase tracking-wider" style={getRoleBadgeStyle(user.role)}>
              {user.role}
            </span>
            <span className="text-[10px] font-mono flex items-center gap-1" style={{ color: 'var(--color-success)' }}>
              <span className="w-1.5 h-1.5 rounded-full animate-pulse" style={{ background: 'var(--color-success)' }} />
              Online
            </span>
          </div>
        </div>

        {/* Nav Links */}
        <nav className="flex-1 px-3 space-y-1 overflow-y-auto">
          <div className="px-3 pb-2 text-[10px] font-bold uppercase tracking-wider" style={{ color: 'var(--text-muted)' }}>
            Navigation
          </div>
          {navLinks.map((item) => <NavItem key={item.href} item={item} />)}
        </nav>

        {/* Bottom */}
        <div className="p-3 space-y-2" style={{ borderTop: '1px solid var(--border-base)' }}>
          <button
            onClick={() => logout()}
            className="w-full flex items-center gap-3 px-3 py-2.5 rounded-xl text-xs font-medium transition-all"
            style={{ color: 'var(--color-danger)', border: '1px solid transparent' }}
          >
            <LogOut className="w-4 h-4" />
            <span>Sign Out</span>
          </button>
        </div>
      </aside>

      {/* Main Content Area */}
      <div className="flex-1 flex flex-col min-w-0 overflow-hidden">
        {/* Top Header */}
        <header
          className="h-16 px-4 sm:px-6 flex items-center justify-between shrink-0"
          style={{ borderBottom: '1px solid var(--border-base)', background: 'var(--bg-surface)' }}
        >
          <div className="flex items-center gap-3">
            <button
              onClick={() => setMobileMenuOpen(!mobileMenuOpen)}
              className="lg:hidden p-2 rounded-xl transition-all"
              style={{ color: 'var(--text-secondary)' }}
              aria-label={mobileMenuOpen ? 'Close menu' : 'Open menu'}
            >
              {mobileMenuOpen ? <X className="w-5 h-5" /> : <Menu className="w-5 h-5" />}
            </button>
            <div>
              <h1 className="text-base sm:text-lg font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>
                {pageTitle || 'Factory MMS'}
              </h1>
              {pageSubtitle && (
                <p className="text-xs hidden sm:block" style={{ color: 'var(--text-secondary)' }}>{pageSubtitle}</p>
              )}
            </div>
          </div>

          <div className="flex items-center gap-1.5">
            {/* Theme Toggle */}
            <ThemeToggle />

            {/* Notification bell — always links to role-specific notif page */}
            <Link
              href={notifRoute}
              id="notif-bell-btn"
              className="relative p-2 rounded-xl border border-transparent transition-all"
              style={{ color: 'var(--text-secondary)' }}
              title="Notifications"
              aria-label={`Notifications (${unreadCount} unread)`}
            >
              <Bell className="w-4 h-4" />
              {unreadCount > 0 && (
                <span className="absolute -top-0.5 -right-0.5 w-4 h-4 rounded-full text-[9px] font-bold flex items-center justify-center"
                  style={{ background: 'var(--color-danger)', color: '#fff' }}>
                  {unreadCount > 9 ? '9+' : unreadCount}
                </span>
              )}
            </Link>

            {/* Role pill */}
            <span className="hidden sm:inline-flex text-xs font-semibold px-2.5 py-1 rounded-full" style={getRoleBadgeStyle(user.role)}>
              {user.role}
            </span>

            {/* Logout */}
            <button
              onClick={() => logout()}
              title="Sign out"
              aria-label="Sign out"
              className="p-2 rounded-xl border border-transparent transition-all"
              style={{ color: 'var(--text-secondary)' }}
            >
              <LogOut className="w-4 h-4" />
            </button>
          </div>
        </header>

        {/* Mobile menu */}
        {mobileMenuOpen && (
          <div
            className="lg:hidden p-4 space-y-2"
            style={{ borderBottom: '1px solid var(--border-base)', background: 'var(--bg-surface)' }}
          >
            <div className="p-3 mb-3 rounded-xl" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}>
              <div className="text-sm font-semibold" style={{ color: 'var(--text-primary)' }}>{user.fullName || user.username}</div>
              <div className="text-xs" style={{ color: 'var(--text-secondary)' }}>{user.email}</div>
              <div className="mt-2">
                <span className="text-[10px] font-bold px-2 py-0.5 rounded-full uppercase" style={getRoleBadgeStyle(user.role)}>
                  {user.role}
                </span>
              </div>
            </div>
            {navLinks.map((item) => {
              const Icon = item.icon;
              return (
                <Link
                  key={item.href}
                  href={item.href}
                  onClick={() => setMobileMenuOpen(false)}
                  className="flex items-center gap-3 px-3 py-2.5 rounded-xl text-sm font-medium transition-all"
                  style={{ color: 'var(--text-secondary)' }}
                >
                  <Icon className="w-4 h-4" style={{ color: 'var(--color-primary)' }} />
                  <span>{item.name}</span>
                </Link>
              );
            })}
            <button
              onClick={() => logout()}
              className="w-full flex items-center gap-3 px-3 py-2.5 rounded-xl text-sm font-medium transition-all"
              style={{ color: 'var(--color-danger)' }}
            >
              <LogOut className="w-4 h-4" />
              <span>Sign Out</span>
            </button>
          </div>
        )}

        {/* Page Content */}
        <main className="flex-1 overflow-y-auto p-4 sm:p-6 lg:p-8" style={{ background: 'var(--bg-base)' }}>
          <div className="max-w-7xl mx-auto">{children}</div>
        </main>
      </div>
    </div>
  );
}

export default AppShell;
