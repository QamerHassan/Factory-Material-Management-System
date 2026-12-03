'use client';

import React, { useState, useEffect, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { DataTable, Column } from '@/components/common/DataTable';
import { FormModal } from '@/components/common/FormModal';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { StatusBadge } from '@/components/common/StatusBadge';
import { masterDataApi } from '@/lib/masterDataApi';
import { Vehicle, PaginationParams } from '@/types/masterData';
import { Plus, Search, Edit3, Power, Truck } from 'lucide-react';
import { AxiosError } from 'axios';

export default function VehiclesPage() {
  const [vehicles, setVehicles] = useState<Vehicle[]>([]);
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
  const [editingItem, setEditingItem] = useState<Vehicle | null>(null);
  const [formData, setFormData] = useState({ vehicleNumber: '', vehicleType: '', description: '' });
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [confirmItem, setConfirmItem] = useState<Vehicle | null>(null);
  const [isStatusSubmitting, setIsStatusSubmitting] = useState(false);

  const fetchVehicles = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await masterDataApi.vehicles.getAll(params);
      setVehicles(data.items);
      setTotalCount(data.totalCount);
    } catch (err) {
      console.error('Failed to load vehicles:', err);
    } finally {
      setIsLoading(false);
    }
  }, [params]);

  useEffect(() => { fetchVehicles(); }, [fetchVehicles]);

  const handleSortChange = (key: string) => {
    setParams((prev) => ({
      ...prev,
      sortBy: key,
      sortDescending: prev.sortBy === key ? !prev.sortDescending : false,
      page: 1,
    }));
  };

  const handleOpenEdit = (item: Vehicle) => {
    setEditingItem(item);
    setFormData({ vehicleNumber: item.vehicleNumber, vehicleType: item.vehicleType || '', description: item.description || '' });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleFormSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.vehicleNumber.trim()) { setFormError('Vehicle number is required.'); return; }
    setIsSubmitting(true);
    setFormError(null);
    try {
      if (editingItem) {
        await masterDataApi.vehicles.update(editingItem.id, formData);
      } else {
        await masterDataApi.vehicles.create(formData);
      }
      setIsModalOpen(false);
      fetchVehicles();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string; details?: string[] }>;
      setFormError(axiosErr.response?.data?.message || 'Failed to save vehicle.');
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleToggleStatus = async () => {
    if (!confirmItem) return;
    setIsStatusSubmitting(true);
    try {
      await masterDataApi.vehicles.updateStatus(confirmItem.id, !confirmItem.isActive);
      setConfirmItem(null);
      fetchVehicles();
    } catch (err: unknown) {
      console.error('Failed to change vehicle status:', err);
    } finally {
      setIsStatusSubmitting(false);
    }
  };

  const columns: Column<Vehicle>[] = [
    {
      header: 'Vehicle Number',
      key: 'vehicleNumber',
      sortable: true,
      render: (item) => (
        <span
          className="font-mono text-xs font-bold px-2.5 py-1 rounded-md"
          style={{
            background: 'var(--bg-elevated)',
            border: '1px solid var(--border-base)',
            color: 'var(--color-info)',
          }}
        >
          {item.vehicleNumber}
        </span>
      ),
    },
    {
      header: 'Vehicle Type',
      key: 'vehicleType',
      sortable: true,
      render: (item) => (
        <span
          className="text-xs px-2.5 py-0.5 rounded-full font-medium"
          style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', border: '1px solid var(--border-base)' }}
        >
          {item.vehicleType || 'General Cargo'}
        </span>
      ),
    },
    {
      header: 'Description',
      key: 'description',
      render: (item) => (
        <span className="text-xs truncate max-w-xs block" style={{ color: 'var(--text-muted)' }}>
          {item.description || '—'}
        </span>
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
            title="Edit vehicle"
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
      pageTitle="Transport Vehicles"
      pageSubtitle="Fleet vehicles, transport trucks, and forklifts authorized for gate material transit"
    >
      <div className="space-y-6">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <div
              className="p-2.5 rounded-xl"
              style={{ background: 'var(--color-info-subtle)', border: '1px solid var(--color-info-border)', color: 'var(--color-info)' }}
            >
              <Truck className="w-5 h-5" />
            </div>
            <div>
              <h1 className="text-xl font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>Vehicles</h1>
              <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Total {totalCount} vehicles in registry</p>
            </div>
          </div>
          <button
            type="button"
            onClick={() => { setEditingItem(null); setFormData({ vehicleNumber: '', vehicleType: '', description: '' }); setFormError(null); setIsModalOpen(true); }}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl font-bold text-sm shadow-lg transition-colors"
            style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
          >
            <Plus className="w-4 h-4" /><span>Add Vehicle</span>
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
              placeholder="Search by license plate, type, description..."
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
          data={vehicles}
          isLoading={isLoading}
          totalCount={totalCount}
          page={params.page || 1}
          pageSize={params.pageSize || 10}
          sortBy={params.sortBy}
          sortDescending={params.sortDescending}
          onPageChange={(page) => setParams((prev) => ({ ...prev, page }))}
          onSortChange={handleSortChange}
          emptyMessage="No vehicles found."
          renderMobileCard={(veh) => (
            <div className="p-4 rounded-xl space-y-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
              <div className="flex items-start justify-between">
                <div>
                  <span className="font-mono text-xs font-bold px-2 py-0.5 rounded" style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--color-info)' }}>
                    {veh.vehicleNumber}
                  </span>
                  <div className="text-xs font-medium mt-1" style={{ color: 'var(--text-secondary)' }}>{veh.vehicleType || 'General Cargo'}</div>
                  {veh.description && <div className="text-xs mt-0.5" style={{ color: 'var(--text-muted)' }}>{veh.description}</div>}
                </div>
                <StatusBadge isActive={veh.isActive} />
              </div>
              <div className="pt-2 flex items-center justify-between text-xs" style={{ borderTop: '1px solid var(--border-base)', color: 'var(--text-muted)' }}>
                <span>{new Date(veh.createdAt).toLocaleDateString()}</span>
                <div className="flex items-center gap-2">
                  <button type="button" onClick={() => handleOpenEdit(veh)} className="p-1.5 rounded-lg" style={{ background: 'var(--bg-elevated)', color: 'var(--color-info)' }}>
                    <Edit3 className="w-3.5 h-3.5" />
                  </button>
                  <button type="button" onClick={() => setConfirmItem(veh)} className="p-1.5 rounded-lg" style={{ background: 'var(--bg-elevated)', color: veh.isActive ? 'var(--color-danger)' : 'var(--color-success)' }}>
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
        title={editingItem ? 'Edit Vehicle' : 'Add New Vehicle'}
        subtitle={editingItem ? `Editing parameters for ${editingItem.vehicleNumber}` : 'Register an authorized logistics vehicle or forklift'}
        error={formError}
        isLoading={isSubmitting}
        submitText={editingItem ? 'Save Changes' : 'Create Vehicle'}
        onClose={() => setIsModalOpen(false)}
        onSubmit={handleFormSubmit}
      >
        <div className="space-y-4">
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
              Vehicle Plate / Identifier <span style={{ color: 'var(--color-info)' }}>*</span>
            </label>
            <input
              type="text" required maxLength={50} placeholder="e.g. TRK-01, VAN-05, FORK-02"
              value={formData.vehicleNumber}
              onChange={(e) => setFormData((prev) => ({ ...prev, vehicleNumber: e.target.value.toUpperCase() }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm font-mono focus:outline-none uppercase"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>Vehicle Type</label>
            <input
              type="text" maxLength={50} placeholder="e.g. Heavy Truck, Delivery Van, Forklift"
              value={formData.vehicleType}
              onChange={(e) => setFormData((prev) => ({ ...prev, vehicleType: e.target.value }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>Description / Capacity</label>
            <textarea
              rows={2} maxLength={255} placeholder="e.g. 10-ton flatbed transport truck, assigned to North Gate"
              value={formData.description}
              onChange={(e) => setFormData((prev) => ({ ...prev, description: e.target.value }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
              style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
            />
          </div>
        </div>
      </FormModal>

      <ConfirmDialog
        isOpen={!!confirmItem}
        title={confirmItem?.isActive ? 'Deactivate Vehicle' : 'Activate Vehicle'}
        message={confirmItem?.isActive
          ? `Are you sure you want to deactivate "${confirmItem?.vehicleNumber}"? Inactive vehicles cannot be selected for gate passage.`
          : `Are you sure you want to re-activate "${confirmItem?.vehicleNumber}"?`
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
