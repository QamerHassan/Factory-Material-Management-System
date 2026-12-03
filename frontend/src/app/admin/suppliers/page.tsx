'use client';

import React, { useState, useEffect, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { DataTable, Column } from '@/components/common/DataTable';
import { FormModal } from '@/components/common/FormModal';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { StatusBadge } from '@/components/common/StatusBadge';
import { masterDataApi } from '@/lib/masterDataApi';
import { Supplier, PaginationParams } from '@/types/masterData';
import { Plus, Search, Edit3, Power, Building2, Mail, Phone } from 'lucide-react';
import { AxiosError } from 'axios';

export default function SuppliersPage() {
  const [suppliers, setSuppliers] = useState<Supplier[]>([]);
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
  const [editingItem, setEditingItem] = useState<Supplier | null>(null);
  const [formData, setFormData] = useState({
    name: '',
    contactPerson: '',
    phone: '',
    email: '',
    address: '',
  });
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [confirmItem, setConfirmItem] = useState<Supplier | null>(null);
  const [isStatusSubmitting, setIsStatusSubmitting] = useState(false);

  const fetchSuppliers = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await masterDataApi.suppliers.getAll(params);
      setSuppliers(data.items);
      setTotalCount(data.totalCount);
    } catch (err) {
      console.error('Failed to load suppliers:', err);
    } finally {
      setIsLoading(false);
    }
  }, [params]);

  useEffect(() => {
    fetchSuppliers();
  }, [fetchSuppliers]);

  const handleSearchChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setParams((prev) => ({ ...prev, search: e.target.value, page: 1 }));
  };

  const handleStatusFilterChange = (statusVal: string) => {
    const isActive = statusVal === '' ? undefined : statusVal === 'active';
    setParams((prev) => ({ ...prev, isActive, page: 1 }));
  };

  const handleSortChange = (key: string) => {
    setParams((prev) => ({
      ...prev,
      sortBy: key,
      sortDescending: prev.sortBy === key ? !prev.sortDescending : false,
      page: 1,
    }));
  };

  const handleOpenAdd = () => {
    setEditingItem(null);
    setFormData({ name: '', contactPerson: '', phone: '', email: '', address: '' });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleOpenEdit = (item: Supplier) => {
    setEditingItem(item);
    setFormData({
      name: item.name,
      contactPerson: item.contactPerson || '',
      phone: item.phone || '',
      email: item.email || '',
      address: item.address || '',
    });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleFormSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim()) {
      setFormError('Supplier name is required.');
      return;
    }
    setIsSubmitting(true);
    setFormError(null);
    try {
      if (editingItem) {
        await masterDataApi.suppliers.update(editingItem.id, formData);
      } else {
        await masterDataApi.suppliers.create(formData);
      }
      setIsModalOpen(false);
      fetchSuppliers();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string; details?: string[] }>;
      const msg =
        axiosErr.response?.data?.message ||
        (Array.isArray(axiosErr.response?.data?.details)
          ? axiosErr.response?.data?.details.join(', ')
          : 'Failed to save supplier.');
      setFormError(msg);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleToggleStatus = async () => {
    if (!confirmItem) return;
    setIsStatusSubmitting(true);
    try {
      await masterDataApi.suppliers.updateStatus(confirmItem.id, !confirmItem.isActive);
      setConfirmItem(null);
      fetchSuppliers();
    } catch (err: unknown) {
      console.error('Failed to change status:', err);
    } finally {
      setIsStatusSubmitting(false);
    }
  };

  const columns: Column<Supplier>[] = [
    {
      header: 'Supplier Name',
      key: 'name',
      sortable: true,
      render: (item) => (
        <div>
          <div className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.name}</div>
          {item.contactPerson && (
            <div className="text-xs" style={{ color: 'var(--text-muted)' }}>Attn: {item.contactPerson}</div>
          )}
        </div>
      ),
    },
    {
      header: 'Contact Info',
      key: 'contact',
      render: (item) => (
        <div className="space-y-1 text-xs" style={{ color: 'var(--text-secondary)' }}>
          {item.phone && (
            <div className="flex items-center gap-1.5" style={{ color: 'var(--text-muted)' }}>
              <Phone className="w-3.5 h-3.5" style={{ color: 'var(--color-info)' }} />
              <span>{item.phone}</span>
            </div>
          )}
          {item.email && (
            <div className="flex items-center gap-1.5" style={{ color: 'var(--text-muted)' }}>
              <Mail className="w-3.5 h-3.5" style={{ color: 'var(--color-info)' }} />
              <span>{item.email}</span>
            </div>
          )}
          {!item.phone && !item.email && <span style={{ color: 'var(--text-muted)' }}>—</span>}
        </div>
      ),
    },
    {
      header: 'Address',
      key: 'address',
      render: (item) => (
        <span className="text-xs truncate max-w-xs block" style={{ color: 'var(--text-muted)' }}>
          {item.address || '—'}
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
            title="Edit supplier"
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
      pageTitle="Suppliers & Vendors"
      pageSubtitle="Authorized external suppliers providing goods and raw material shipments"
    >
      <div className="space-y-6">
        {/* Action Header */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <div
              className="p-2.5 rounded-xl"
              style={{
                background: 'var(--color-info-subtle)',
                border: '1px solid var(--color-info-border)',
                color: 'var(--color-info)',
              }}
            >
              <Building2 className="w-5 h-5" />
            </div>
            <div>
              <h1 className="text-xl font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>Suppliers</h1>
              <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Total {totalCount} registered vendors</p>
            </div>
          </div>
          <button
            type="button"
            onClick={handleOpenAdd}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl font-bold text-sm shadow-lg transition-colors"
            style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
          >
            <Plus className="w-4 h-4" />
            <span>Add Supplier</span>
          </button>
        </div>

        {/* Filter Bar */}
        <div
          className="p-3 rounded-2xl flex flex-col sm:flex-row items-center justify-between gap-3"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          <div className="relative w-full sm:w-80">
            <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
            <input
              type="text"
              placeholder="Search by name, contact, phone, email..."
              value={params.search || ''}
              onChange={handleSearchChange}
              className="w-full pl-9 pr-4 py-2 rounded-xl text-xs focus:outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>
          <div className="flex items-center gap-2 w-full sm:w-auto">
            <span className="text-xs font-semibold" style={{ color: 'var(--text-muted)' }}>Status:</span>
            <select
              value={params.isActive === undefined ? '' : params.isActive ? 'active' : 'inactive'}
              onChange={(e) => handleStatusFilterChange(e.target.value)}
              className="px-3 py-1.5 rounded-xl text-xs focus:outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            >
              <option value="">All Statuses</option>
              <option value="active">Active Only</option>
              <option value="inactive">Inactive Only</option>
            </select>
          </div>
        </div>

        {/* Data Table */}
        <DataTable
          columns={columns}
          data={suppliers}
          isLoading={isLoading}
          totalCount={totalCount}
          page={params.page || 1}
          pageSize={params.pageSize || 10}
          sortBy={params.sortBy}
          sortDescending={params.sortDescending}
          onPageChange={(page) => setParams((prev) => ({ ...prev, page }))}
          onSortChange={handleSortChange}
          emptyMessage="No suppliers found."
          renderMobileCard={(sup) => (
            <div
              className="p-4 rounded-xl space-y-3"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
            >
              <div className="flex items-start justify-between">
                <div>
                  <div className="font-bold text-base" style={{ color: 'var(--text-primary)' }}>{sup.name}</div>
                  {sup.contactPerson && (
                    <div className="text-xs" style={{ color: 'var(--text-muted)' }}>Attn: {sup.contactPerson}</div>
                  )}
                </div>
                <StatusBadge isActive={sup.isActive} />
              </div>
              <div className="text-xs space-y-1" style={{ color: 'var(--text-secondary)' }}>
                {sup.phone && (
                  <div className="flex items-center gap-1.5" style={{ color: 'var(--text-muted)' }}>
                    <Phone className="w-3.5 h-3.5" style={{ color: 'var(--color-info)' }} />
                    <span>{sup.phone}</span>
                  </div>
                )}
                {sup.email && (
                  <div className="flex items-center gap-1.5" style={{ color: 'var(--text-muted)' }}>
                    <Mail className="w-3.5 h-3.5" style={{ color: 'var(--color-info)' }} />
                    <span>{sup.email}</span>
                  </div>
                )}
              </div>
              <div
                className="pt-2 flex items-center justify-between text-xs"
                style={{ borderTop: '1px solid var(--border-base)', color: 'var(--text-muted)' }}
              >
                <span>{new Date(sup.createdAt).toLocaleDateString()}</span>
                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={() => handleOpenEdit(sup)}
                    className="p-1.5 rounded-lg"
                    style={{ background: 'var(--bg-elevated)', color: 'var(--color-info)' }}
                  >
                    <Edit3 className="w-3.5 h-3.5" />
                  </button>
                  <button
                    type="button"
                    onClick={() => setConfirmItem(sup)}
                    className="p-1.5 rounded-lg"
                    style={{
                      background: 'var(--bg-elevated)',
                      color: sup.isActive ? 'var(--color-danger)' : 'var(--color-success)',
                    }}
                  >
                    <Power className="w-3.5 h-3.5" />
                  </button>
                </div>
              </div>
            </div>
          )}
        />
      </div>

      {/* Add / Edit Form Modal */}
      <FormModal
        isOpen={isModalOpen}
        title={editingItem ? 'Edit Supplier' : 'Add New Supplier'}
        subtitle={
          editingItem
            ? `Editing information for ${editingItem.name}`
            : 'Register a new external goods vendor'
        }
        error={formError}
        isLoading={isSubmitting}
        submitText={editingItem ? 'Save Changes' : 'Create Supplier'}
        onClose={() => setIsModalOpen(false)}
        onSubmit={handleFormSubmit}
      >
        <div className="space-y-4">
          {[
            { label: 'Supplier / Company Name', key: 'name', required: true, placeholder: 'e.g. Apex Industrial Supplies', type: 'text', maxLength: 150 },
            { label: 'Contact Person', key: 'contactPerson', placeholder: 'e.g. John Miller (Sales Lead)', type: 'text', maxLength: 100 },
          ].map(({ label, key, required, placeholder, type, maxLength }) => (
            <div key={key}>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
                {label} {required && <span style={{ color: 'var(--color-info)' }}>*</span>}
              </label>
              <input
                type={type}
                required={required}
                maxLength={maxLength}
                placeholder={placeholder}
                value={(formData as any)[key]}
                onChange={(e) => setFormData((prev) => ({ ...prev, [key]: e.target.value }))}
                className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--input-border)',
                  color: 'var(--input-text)',
                }}
              />
            </div>
          ))}
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            {[
              { label: 'Phone Number', key: 'phone', placeholder: '+1 555-0101', type: 'text', maxLength: 50 },
              { label: 'Email Address', key: 'email', placeholder: 'sales@company.com', type: 'email', maxLength: 100 },
            ].map(({ label, key, placeholder, type, maxLength }) => (
              <div key={key}>
                <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
                  {label}
                </label>
                <input
                  type={type}
                  maxLength={maxLength}
                  placeholder={placeholder}
                  value={(formData as any)[key]}
                  onChange={(e) => setFormData((prev) => ({ ...prev, [key]: e.target.value }))}
                  className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
                  style={{
                    background: 'var(--input-bg)',
                    border: '1px solid var(--input-border)',
                    color: 'var(--input-text)',
                  }}
                />
              </div>
            ))}
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
              Physical / Dispatch Address
            </label>
            <textarea
              rows={2}
              maxLength={300}
              placeholder="Street address, city, warehouse dock number..."
              value={formData.address}
              onChange={(e) => setFormData((prev) => ({ ...prev, address: e.target.value }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>
        </div>
      </FormModal>

      {/* Status Confirm Dialog */}
      <ConfirmDialog
        isOpen={!!confirmItem}
        title={confirmItem?.isActive ? 'Deactivate Supplier' : 'Activate Supplier'}
        message={
          confirmItem?.isActive
            ? `Are you sure you want to deactivate "${confirmItem?.name}"? Inactive suppliers cannot be selected for new material requests.`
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
