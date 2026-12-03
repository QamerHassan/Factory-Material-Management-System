'use client';

import React, { useState, useEffect, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { DataTable, Column } from '@/components/common/DataTable';
import { FormModal } from '@/components/common/FormModal';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { StatusBadge } from '@/components/common/StatusBadge';
import { masterDataApi } from '@/lib/masterDataApi';
import { Driver, PaginationParams } from '@/types/masterData';
import { Plus, Search, Edit3, Power, UserCheck, Phone, CreditCard } from 'lucide-react';
import { AxiosError } from 'axios';

export default function DriversPage() {
  const [drivers, setDrivers] = useState<Driver[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [isLoading, setIsLoading] = useState(true);

  const [params, setParams] = useState<PaginationParams>({
    page: 1,
    pageSize: 10,
    search: '',
    sortBy: 'createdAt',
    sortDescending: true,
  });

  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingItem, setEditingItem] = useState<Driver | null>(null);
  const [formData, setFormData] = useState({ name: '', phone: '', licenseNumber: '' });
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [confirmItem, setConfirmItem] = useState<Driver | null>(null);
  const [isStatusSubmitting, setIsStatusSubmitting] = useState(false);

  const fetchDrivers = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await masterDataApi.drivers.getAll(params);
      setDrivers(data.items);
      setTotalCount(data.totalCount);
    } catch (err) {
      console.error('Failed to load drivers:', err);
    } finally {
      setIsLoading(false);
    }
  }, [params]);

  useEffect(() => { fetchDrivers(); }, [fetchDrivers]);

  const handleSortChange = (key: string) => {
    setParams((prev) => ({
      ...prev,
      sortBy: key,
      sortDescending: prev.sortBy === key ? !prev.sortDescending : false,
      page: 1,
    }));
  };

  const handleOpenEdit = (item: Driver) => {
    setEditingItem(item);
    setFormData({ name: item.name, phone: item.phone || '', licenseNumber: item.licenseNumber || '' });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleFormSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim()) { setFormError('Driver name is required.'); return; }
    setIsSubmitting(true);
    setFormError(null);
    try {
      if (editingItem) {
        await masterDataApi.drivers.update(editingItem.id, formData);
      } else {
        await masterDataApi.drivers.create(formData);
      }
      setIsModalOpen(false);
      fetchDrivers();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string; details?: string[] }>;
      setFormError(axiosErr.response?.data?.message || 'Failed to save driver.');
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleToggleStatus = async () => {
    if (!confirmItem) return;
    setIsStatusSubmitting(true);
    try {
      await masterDataApi.drivers.updateStatus(confirmItem.id, !confirmItem.isActive);
      setConfirmItem(null);
      fetchDrivers();
    } catch (err: unknown) {
      console.error('Failed to change driver status:', err);
    } finally {
      setIsStatusSubmitting(false);
    }
  };

  const columns: Column<Driver>[] = [
    {
      header: 'Driver Name',
      key: 'name',
      sortable: true,
      render: (item) => <div className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.name}</div>,
    },
    {
      header: 'Phone Number',
      key: 'phone',
      render: (item) =>
        item.phone ? (
          <div className="flex items-center gap-1.5 text-xs" style={{ color: 'var(--text-secondary)' }}>
            <Phone className="w-3.5 h-3.5" style={{ color: 'var(--color-info)' }} />
            <span>{item.phone}</span>
          </div>
        ) : (
          <span style={{ color: 'var(--text-muted)' }}>—</span>
        ),
    },
    {
      header: 'License Number',
      key: 'licenseNumber',
      sortable: true,
      render: (item) =>
        item.licenseNumber ? (
          <div className="flex items-center gap-1.5 text-xs font-mono" style={{ color: 'var(--color-info)' }}>
            <CreditCard className="w-3.5 h-3.5" style={{ color: 'var(--text-muted)' }} />
            <span>{item.licenseNumber}</span>
          </div>
        ) : (
          <span style={{ color: 'var(--text-muted)' }}>—</span>
        ),
    },
    {
      header: 'Status',
      key: 'isActive',
      sortable: true,
      render: (item) => <StatusBadge isActive={item.isActive} />,
    },
    {
      header: 'Created Date',
      key: 'createdAt',
      sortable: true,
      render: (item) => (
        <span className="text-xs font-mono" style={{ color: 'var(--text-muted)' }}>
          {new Date(item.createdAt).toLocaleDateString()}
        </span>
      ),
    },
    {
      header: 'Actions',
      key: 'actions',
      className: 'text-right',
      render: (item) => (
        <div className="flex items-center justify-end gap-2">
          <button
            type="button"
            onClick={() => handleOpenEdit(item)}
            className="p-1.5 rounded-lg transition-colors"
            style={{ color: 'var(--text-muted)' }}
            title="Edit driver"
          >
            <Edit3 className="w-4 h-4" />
          </button>
          <button
            type="button"
            onClick={() => setConfirmItem(item)}
            className="p-1.5 rounded-lg transition-colors"
            style={{ color: item.isActive ? 'var(--color-danger)' : 'var(--color-success)' }}
            title={item.isActive ? 'Deactivate' : 'Activate'}
          >
            <Power className="w-4 h-4" />
          </button>
        </div>
      ),
    },
  ];

  return (
    <AppShell
      allowedRoles={['ADMIN']}
      pageTitle="Transport Drivers"
      pageSubtitle="Registered drivers authorized for cargo transport and gate verification"
    >
      <div className="space-y-6">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <div
              className="p-2.5 rounded-xl"
              style={{ background: 'var(--color-info-subtle)', border: '1px solid var(--color-info-border)', color: 'var(--color-info)' }}
            >
              <UserCheck className="w-5 h-5" />
            </div>
            <div>
              <h1 className="text-xl font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>Drivers</h1>
              <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Total {totalCount} drivers registered</p>
            </div>
          </div>
          <button
            type="button"
            onClick={() => { setEditingItem(null); setFormData({ name: '', phone: '', licenseNumber: '' }); setFormError(null); setIsModalOpen(true); }}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl font-bold text-sm shadow-lg transition-colors"
            style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
          >
            <Plus className="w-4 h-4" /><span>Add Driver</span>
          </button>
        </div>

        <div
          className="p-3 rounded-2xl flex flex-col sm:flex-row items-center justify-between gap-3"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          <div className="relative w-full sm:w-80">
            <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
            <input
              type="text"
              placeholder="Search by name, phone, license..."
              value={params.search || ''}
              onChange={(e) => setParams((prev) => ({ ...prev, search: e.target.value, page: 1 }))}
              className="w-full pl-9 pr-4 py-2 rounded-xl text-xs focus:outline-none"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>
          <div className="flex items-center gap-2 w-full sm:w-auto">
            <span className="text-xs font-semibold" style={{ color: 'var(--text-muted)' }}>Status:</span>
            <select
              value={params.isActive === undefined ? '' : params.isActive ? 'active' : 'inactive'}
              onChange={(e) => { const v = e.target.value; setParams((prev) => ({ ...prev, isActive: v === '' ? undefined : v === 'active', page: 1 })); }}
              className="px-3 py-1.5 rounded-xl text-xs focus:outline-none"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            >
              <option value="">All Statuses</option>
              <option value="active">Active Only</option>
              <option value="inactive">Inactive Only</option>
            </select>
          </div>
        </div>

        <DataTable
          columns={columns}
          data={drivers}
          isLoading={isLoading}
          totalCount={totalCount}
          page={params.page || 1}
          pageSize={params.pageSize || 10}
          sortBy={params.sortBy}
          sortDescending={params.sortDescending}
          onPageChange={(page) => setParams((prev) => ({ ...prev, page }))}
          onSortChange={handleSortChange}
          emptyMessage="No drivers found."
          renderMobileCard={(drv) => (
            <div className="p-4 rounded-xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="flex items-start justify-between">
                <div>
                  <div className="font-bold text-base" style={{ color: 'var(--text-primary)' }}>{drv.name}</div>
                  {drv.licenseNumber && <div className="text-xs font-mono mt-0.5" style={{ color: 'var(--text-muted)' }}>Lic: {drv.licenseNumber}</div>}
                  {drv.phone && <div className="text-xs mt-0.5" style={{ color: 'var(--text-muted)' }}>{drv.phone}</div>}
                </div>
                <StatusBadge isActive={drv.isActive} />
              </div>
              <div className="pt-2 flex items-center justify-between text-xs" style={{ borderTop: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
                <span>{new Date(drv.createdAt).toLocaleDateString()}</span>
                <div className="flex items-center gap-2">
                  <button type="button" onClick={() => handleOpenEdit(drv)} className="p-1.5 rounded-lg" style={{ background: 'var(--bg-elevated)', color: 'var(--color-info)' }}>
                    <Edit3 className="w-3.5 h-3.5" />
                  </button>
                  <button type="button" onClick={() => setConfirmItem(drv)} className="p-1.5 rounded-lg" style={{ background: 'var(--bg-elevated)', color: drv.isActive ? 'var(--color-danger)' : 'var(--color-success)' }}>
                    <Power className="w-3.5 h-3.5" />
                  </button>
                </div>
              </div>
            </div>
          )}
        />
      </div>

      <FormModal
        isOpen={isModalOpen}
        title={editingItem ? 'Edit Driver' : 'Add New Driver'}
        subtitle={editingItem ? `Editing profile for driver: ${editingItem.name}` : 'Register a transport driver for gate verification'}
        error={formError}
        isLoading={isSubmitting}
        submitText={editingItem ? 'Save Changes' : 'Create Driver'}
        onClose={() => setIsModalOpen(false)}
        onSubmit={handleFormSubmit}
      >
        <div className="space-y-4">
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
              Driver Full Name <span style={{ color: 'var(--color-info)' }}>*</span>
            </label>
            <input
              type="text" required maxLength={100} placeholder="e.g. Robert Fox"
              value={formData.name}
              onChange={(e) => setFormData((prev) => ({ ...prev, name: e.target.value }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>Contact Phone</label>
              <input
                type="text" maxLength={50} placeholder="+1 555-0201"
                value={formData.phone}
                onChange={(e) => setFormData((prev) => ({ ...prev, phone: e.target.value }))}
                className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
                style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
              />
            </div>
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>Driver License Number</label>
              <input
                type="text" maxLength={50} placeholder="CDL-A-98124"
                value={formData.licenseNumber}
                onChange={(e) => setFormData((prev) => ({ ...prev, licenseNumber: e.target.value.toUpperCase() }))}
                className="w-full px-3.5 py-2.5 rounded-xl text-sm font-mono focus:outline-none uppercase"
                style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
              />
            </div>
          </div>
        </div>
      </FormModal>

      <ConfirmDialog
        isOpen={!!confirmItem}
        title={confirmItem?.isActive ? 'Deactivate Driver' : 'Activate Driver'}
        message={confirmItem?.isActive
          ? `Are you sure you want to deactivate "${confirmItem?.name}"? Inactive drivers cannot be assigned to cargo transit requests.`
          : `Are you sure you want to re-activate "${confirmItem?.name}"?`
        }
        confirmText={confirmItem?.isActive ? 'Deactivate' : 'Activate'}
        isDestructive={confirmItem?.isActive}
        isLoading={isStatusSubmitting}
        onConfirm={handleToggleStatus}
        onCancel={() => setConfirmItem(null)}
      />
    </AppShell>
  );
}
