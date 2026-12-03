'use client';

import React, { useState, useEffect, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { DataTable, Column } from '@/components/common/DataTable';
import { FormModal } from '@/components/common/FormModal';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { StatusBadge } from '@/components/common/StatusBadge';
import { usersApi, UserItem, CreateUserData } from '@/lib/usersApi';
import { Plus, Search, Power, Shield, KeyRound, RefreshCw } from 'lucide-react';
import { AxiosError } from 'axios';

const SYSTEM_ROLES = ['ADMIN', 'MANAGER', 'CHECKER', 'GATE_OPERATOR', 'EMPLOYEE'];

export default function AdminUsersPage() {
  const [users, setUsers] = useState<UserItem[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [roleFilter, setRoleFilter] = useState('');

  // Pagination
  const [page, setPage] = useState(1);
  const pageSize = 15;

  // Create Modal State
  const [isCreateOpen, setIsCreateOpen] = useState(false);
  const [createData, setCreateData] = useState<CreateUserData>({
    username: '',
    email: '',
    password: '',
    fullName: '',
    role: 'EMPLOYEE',
    phone: '',
  });
  const [createError, setCreateError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  // Status Toggle Confirm Dialog
  const [statusUser, setStatusUser] = useState<UserItem | null>(null);
  const [isStatusSubmitting, setIsStatusSubmitting] = useState(false);

  // Role Edit Modal
  const [roleUser, setRoleUser] = useState<UserItem | null>(null);
  const [selectedRole, setSelectedRole] = useState('');
  const [roleError, setRoleError] = useState<string | null>(null);
  const [isRoleSubmitting, setIsRoleSubmitting] = useState(false);

  // Password Reset Modal
  const [resetUser, setResetUser] = useState<UserItem | null>(null);
  const [newPassword, setNewPassword] = useState('');
  const [resetError, setResetError] = useState<string | null>(null);
  const [isResetSubmitting, setIsResetSubmitting] = useState(false);

  // Success Notification
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  const showSuccess = (msg: string) => {
    setSuccessMessage(msg);
    setTimeout(() => setSuccessMessage(null), 4000);
  };

  const fetchUsers = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await usersApi.getUsers({
        search: search.trim() || undefined,
        role: roleFilter || undefined,
      });
      setUsers(data);
    } catch (err) {
      console.error('Failed to load users:', err);
    } finally {
      setIsLoading(false);
    }
  }, [search, roleFilter]);

  useEffect(() => {
    fetchUsers();
  }, [fetchUsers]);

  // Handle Create User
  const handleCreateSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setCreateError(null);
    setIsSubmitting(true);

    try {
      await usersApi.createUser(createData);
      setIsCreateOpen(false);
      setCreateData({
        username: '',
        email: '',
        password: '',
        fullName: '',
        role: 'EMPLOYEE',
        phone: '',
      });
      showSuccess('User account successfully provisioned.');
      fetchUsers();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string }>;
      setCreateError(axiosErr.response?.data?.message || 'Failed to create user.');
    } finally {
      setIsSubmitting(false);
    }
  };

  // Handle Toggle Status
  const handleToggleStatus = async () => {
    if (!statusUser) return;
    setIsStatusSubmitting(true);
    try {
      const nextStatus = !statusUser.isActive;
      await usersApi.updateStatus(statusUser.id, nextStatus);
      setStatusUser(null);
      showSuccess(`User account ${nextStatus ? 'activated' : 'deactivated'} successfully.`);
      fetchUsers();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string }>;
      alert(axiosErr.response?.data?.message || 'Failed to update user status.');
    } finally {
      setIsStatusSubmitting(false);
    }
  };

  // Handle Role Change
  const handleRoleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!roleUser) return;
    setRoleError(null);
    setIsRoleSubmitting(true);
    try {
      await usersApi.updateRole(roleUser.id, selectedRole);
      setRoleUser(null);
      showSuccess(`Role for ${roleUser.username} updated to ${selectedRole}.`);
      fetchUsers();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string }>;
      setRoleError(axiosErr.response?.data?.message || 'Failed to update role.');
    } finally {
      setIsRoleSubmitting(false);
    }
  };

  // Handle Password Reset
  const handleResetSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!resetUser) return;
    if (newPassword.length < 8) {
      setResetError('Password must be at least 8 characters long.');
      return;
    }
    setResetError(null);
    setIsResetSubmitting(true);
    try {
      await usersApi.resetPassword(resetUser.id, newPassword);
      setResetUser(null);
      setNewPassword('');
      showSuccess(`Password reset for ${resetUser.username}.`);
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string }>;
      setResetError(axiosErr.response?.data?.message || 'Failed to reset password.');
    } finally {
      setIsResetSubmitting(false);
    }
  };

  const columns: Column<UserItem>[] = [
    {
      key: 'username',
      header: 'Username',
      render: (u: UserItem) => (
        <div>
          <span className="font-semibold tracking-wide" style={{ color: 'var(--text-primary)' }}>{u.username}</span>
          <div className="text-xs" style={{ color: 'var(--text-secondary)' }}>{u.fullName}</div>
        </div>
      ),
    },
    {
      key: 'email',
      header: 'Email / Phone',
      render: (u: UserItem) => (
        <div className="text-sm">
          <div style={{ color: 'var(--text-primary)' }}>{u.email}</div>
          {u.phone && <div className="text-xs" style={{ color: 'var(--text-secondary)' }}>{u.phone}</div>}
        </div>
      ),
    },
    {
      key: 'roles',
      header: 'Role',
      render: (u: UserItem) => (
        <div className="flex flex-wrap gap-1">
          {u.roles.map((r) => (
            <span
              key={r}
              className="px-2 py-0.5 rounded text-xs font-semibold"
              style={
                r === 'ADMIN'
                  ? { background: 'rgba(244,63,94,0.15)', color: '#f43f5e', border: '1px solid rgba(244,63,94,0.3)' }
                  : r === 'MANAGER'
                  ? { background: 'rgba(16,185,129,0.15)', color: '#10b981', border: '1px solid rgba(16,185,129,0.3)' }
                  : r === 'CHECKER'
                  ? { background: 'rgba(245,158,11,0.15)', color: '#d97706', border: '1px solid rgba(245,158,11,0.3)' }
                  : r.includes('GATE')
                  ? { background: 'rgba(139,92,246,0.15)', color: '#8b5cf6', border: '1px solid rgba(139,92,246,0.3)' }
                  : { background: 'rgba(59,130,246,0.15)', color: '#3b82f6', border: '1px solid rgba(59,130,246,0.3)' }
              }
            >
              {r}
            </span>
          ))}
        </div>
      ),
    },
    {
      key: 'isActive',
      header: 'Status',
      render: (u: UserItem) => (
        <StatusBadge isActive={u.isActive} />
      ),
    },
    {
      key: 'actions',
      header: 'Actions',
      className: 'text-right',
      render: (u: UserItem) => (
        <div className="flex items-center justify-end gap-2">
          {/* Change Role */}
          <button
            onClick={() => {
              setRoleUser(u);
              setSelectedRole(u.roles[0] || 'EMPLOYEE');
              setRoleError(null);
            }}
            className="p-1.5 rounded transition-colors hover:text-amber-400 hover:bg-[var(--bg-elevated)]"
            style={{ color: 'var(--text-secondary)' }}
            title="Change Role"
          >
            <Shield className="w-4 h-4" />
          </button>

          {/* Reset Password */}
          <button
            onClick={() => {
              setResetUser(u);
              setNewPassword('');
              setResetError(null);
            }}
            className="p-1.5 rounded transition-colors hover:text-cyan-400 hover:bg-[var(--bg-elevated)]"
            style={{ color: 'var(--text-secondary)' }}
            title="Reset Password"
          >
            <KeyRound className="w-4 h-4" />
          </button>

          {/* Toggle Active/Inactive */}
          <button
            onClick={() => setStatusUser(u)}
            className="p-1.5 rounded transition-colors hover:bg-[var(--bg-elevated)]"
            style={{
              color: u.isActive ? 'var(--color-danger)' : 'var(--color-success)',
            }}
            title={u.isActive ? 'Deactivate User' : 'Activate User'}
          >
            <Power className="w-4 h-4" />
          </button>
        </div>
      ),
    },
  ];

  return (
    <AppShell allowedRoles={['ADMIN']} pageTitle="User Management" pageSubtitle="Directory of authorized system users and RBAC role assignments.">
      <div className="space-y-6">
        {/* Banner Alert */}
        {successMessage && (
          <div
            className="p-4 rounded-xl text-sm flex items-center justify-between"
            style={{
              background: 'rgba(16, 185, 129, 0.12)',
              border: '1px solid rgba(16, 185, 129, 0.3)',
              color: 'var(--color-success)',
            }}
          >
            <span>{successMessage}</span>
            <button onClick={() => setSuccessMessage(null)} className="text-xs underline hover:opacity-80">
              Dismiss
            </button>
          </div>
        )}

        {/* Controls Toolbar */}
        <div className="flex flex-col sm:flex-row gap-4 items-stretch sm:items-center justify-between">
          <div className="flex flex-1 gap-3">
            <div className="relative flex-1 max-w-sm">
              <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
              <input
                type="text"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Search username, name, email..."
                className="w-full pl-9 pr-4 py-2 rounded-xl text-sm outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              />
            </div>
            <select
              value={roleFilter}
              onChange={(e) => setRoleFilter(e.target.value)}
              className="px-3 py-2 rounded-xl text-sm outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-primary)',
              }}
            >
              <option value="">All Roles</option>
              {SYSTEM_ROLES.map((r) => (
                <option key={r} value={r}>
                  {r}
                </option>
              ))}
            </select>
          </div>

          <div className="flex gap-2">
            <button
              onClick={() => fetchUsers()}
              className="p-2 rounded-xl transition-colors hover:bg-[var(--bg-elevated)]"
              style={{
                background: 'var(--bg-surface)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-secondary)',
              }}
              title="Refresh List"
            >
              <RefreshCw className={`w-4 h-4 ${isLoading ? 'animate-spin' : ''}`} />
            </button>
            <button
              onClick={() => {
                setCreateError(null);
                setIsCreateOpen(true);
              }}
              className="flex items-center gap-2 px-4 py-2 rounded-xl text-sm font-semibold transition-colors"
              style={{
                background: 'var(--color-primary)',
                color: 'var(--color-primary-fg)',
              }}
            >
              <Plus className="w-4 h-4" />
              Provision User
            </button>
          </div>
        </div>

        {/* User Table */}
        <DataTable
          data={users}
          columns={columns}
          isLoading={isLoading}
          totalCount={users.length}
          page={page}
          pageSize={pageSize}
          onPageChange={setPage}
          emptyMessage="No users found matching the filter criteria."
        />

        {/* Provision Modal */}
        <FormModal
          isOpen={isCreateOpen}
          onClose={() => setIsCreateOpen(false)}
          onSubmit={handleCreateSubmit}
          title="Provision System User"
          isLoading={isSubmitting}
          submitText={isSubmitting ? 'Creating...' : 'Create Account'}
        >
          <div className="space-y-4">
            {createError && (
              <div
                className="p-3 rounded-lg text-sm"
                style={{
                  background: 'rgba(244, 63, 94, 0.1)',
                  border: '1px solid rgba(244, 63, 94, 0.25)',
                  color: 'var(--color-danger)',
                }}
              >
                {createError}
              </div>
            )}
            <div>
              <label className="block text-xs font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>Username *</label>
              <input
                type="text"
                required
                value={createData.username}
                onChange={(e) => setCreateData({ ...createData, username: e.target.value })}
                className="w-full px-3 py-2 rounded-xl text-sm outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
                placeholder="e.g. jsmith"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>Full Name *</label>
              <input
                type="text"
                required
                value={createData.fullName}
                onChange={(e) => setCreateData({ ...createData, fullName: e.target.value })}
                className="w-full px-3 py-2 rounded-xl text-sm outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
                placeholder="e.g. John Smith"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>Email *</label>
              <input
                type="email"
                required
                value={createData.email}
                onChange={(e) => setCreateData({ ...createData, email: e.target.value })}
                className="w-full px-3 py-2 rounded-xl text-sm outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
                placeholder="jsmith@factorymms.local"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>Password * (Min 8 chars, 1 uppercase, 1 digit, 1 special)</label>
              <input
                type="password"
                required
                value={createData.password}
                onChange={(e) => setCreateData({ ...createData, password: e.target.value })}
                className="w-full px-3 py-2 rounded-xl text-sm outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
                placeholder="••••••••••••"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>Assigned Role *</label>
              <select
                value={createData.role}
                onChange={(e) => setCreateData({ ...createData, role: e.target.value })}
                className="w-full px-3 py-2 rounded-xl text-sm outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              >
                {SYSTEM_ROLES.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium mb-1" style={{ color: 'var(--text-secondary)' }}>Phone Number (Optional)</label>
              <input
                type="tel"
                value={createData.phone || ''}
                onChange={(e) => setCreateData({ ...createData, phone: e.target.value })}
                className="w-full px-3 py-2 rounded-xl text-sm outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
                placeholder="+1 555-0199"
              />
            </div>
          </div>
        </FormModal>

        {/* Change Role Modal */}
        <FormModal
          isOpen={!!roleUser}
          onClose={() => setRoleUser(null)}
          onSubmit={handleRoleSubmit}
          title={`Modify Role: ${roleUser?.username}`}
          isLoading={isRoleSubmitting}
          submitText={isRoleSubmitting ? 'Updating...' : 'Save Role'}
        >
          <div className="space-y-4">
            {roleError && (
              <div className="p-3 bg-rose-500/10 border border-rose-500/30 rounded-lg text-rose-300 text-sm">
                {roleError}
              </div>
            )}
            <div>
              <label className="block text-xs font-medium text-neutral-300 mb-1">Select System Role</label>
              <select
                value={selectedRole}
                onChange={(e) => setSelectedRole(e.target.value)}
                className="w-full px-3 py-2 bg-neutral-950 border border-neutral-800 rounded-lg text-sm text-white focus:outline-none focus:ring-1 focus:ring-indigo-500"
              >
                {SYSTEM_ROLES.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </select>
            </div>
          </div>
        </FormModal>

        {/* Password Reset Modal */}
        <FormModal
          isOpen={!!resetUser}
          onClose={() => setResetUser(null)}
          onSubmit={handleResetSubmit}
          title={`Reset Password: ${resetUser?.username}`}
          isLoading={isResetSubmitting}
          submitText={isResetSubmitting ? 'Resetting...' : 'Reset Password'}
        >
          <div className="space-y-4">
            {resetError && (
              <div className="p-3 bg-rose-500/10 border border-rose-500/30 rounded-lg text-rose-300 text-sm">
                {resetError}
              </div>
            )}
            <div>
              <label className="block text-xs font-medium text-neutral-300 mb-1">New Password (Min 8 chars)</label>
              <input
                type="password"
                required
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                placeholder="Enter strong new password"
                className="w-full px-3 py-2 bg-neutral-950 border border-neutral-800 rounded-lg text-sm text-white focus:outline-none focus:ring-1 focus:ring-indigo-500"
              />
            </div>
          </div>
        </FormModal>

        {/* Status Toggle Confirm */}
        <ConfirmDialog
          isOpen={!!statusUser}
          title={statusUser?.isActive ? 'Deactivate Account' : 'Activate Account'}
          message={`Are you sure you want to ${statusUser?.isActive ? 'deactivate' : 'activate'} the account for "${statusUser?.username}" (${statusUser?.fullName})?`}
          confirmText={statusUser?.isActive ? 'Deactivate' : 'Activate'}
          isDestructive={statusUser?.isActive}
          isLoading={isStatusSubmitting}
          onConfirm={handleToggleStatus}
          onCancel={() => setStatusUser(null)}
        />
      </div>
    </AppShell>
  );
}
