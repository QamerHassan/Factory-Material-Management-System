'use client';

import React, { useState, useEffect, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { DataTable, Column } from '@/components/common/DataTable';
import { FormModal } from '@/components/common/FormModal';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { StatusBadge } from '@/components/common/StatusBadge';
import { masterDataApi } from '@/lib/masterDataApi';
import { Category, PaginationParams } from '@/types/masterData';
import { Plus, Search, Edit3, Power, Layers } from 'lucide-react';
import { AxiosError } from 'axios';

export default function CategoriesPage() {
  const [categories, setCategories] = useState<Category[]>([]);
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
  const [editingItem, setEditingItem] = useState<Category | null>(null);
  const [formData, setFormData] = useState({ name: '', description: '' });
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [confirmItem, setConfirmItem] = useState<Category | null>(null);
  const [isStatusSubmitting, setIsStatusSubmitting] = useState(false);

  const fetchCategories = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await masterDataApi.categories.getAll(params);
      setCategories(data.items);
      setTotalCount(data.totalCount);
    } catch (err) {
      console.error('Failed to load categories:', err);
    } finally {
      setIsLoading(false);
    }
  }, [params]);

  useEffect(() => {
    fetchCategories();
  }, [fetchCategories]);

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
    setFormData({ name: '', description: '' });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleOpenEdit = (item: Category) => {
    setEditingItem(item);
    setFormData({ name: item.name, description: item.description || '' });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleFormSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim()) {
      setFormError('Category name is required.');
      return;
    }

    setIsSubmitting(true);
    setFormError(null);

    try {
      if (editingItem) {
        await masterDataApi.categories.update(editingItem.id, formData);
      } else {
        await masterDataApi.categories.create(formData);
      }
      setIsModalOpen(false);
      fetchCategories();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string; details?: string[] }>;
      const msg =
        axiosErr.response?.data?.message ||
        (Array.isArray(axiosErr.response?.data?.details)
          ? axiosErr.response?.data?.details.join(', ')
          : 'Failed to save category.');
      setFormError(msg);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleToggleStatus = async () => {
    if (!confirmItem) return;
    setIsStatusSubmitting(true);
    try {
      await masterDataApi.categories.updateStatus(confirmItem.id, !confirmItem.isActive);
      setConfirmItem(null);
      fetchCategories();
    } catch (err: unknown) {
      console.error('Failed to change status:', err);
    } finally {
      setIsStatusSubmitting(false);
    }
  };

  const columns: Column<Category>[] = [
    {
      header: 'Category Name',
      key: 'name',
      sortable: true,
      render: (item) => (
        <div>
          <div className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.name}</div>
          {item.description && (
            <div className="text-xs truncate max-w-xs" style={{ color: 'var(--text-muted)' }}>{item.description}</div>
          )}
        </div>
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
            title="Edit category"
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
      pageTitle="Material Categories"
      pageSubtitle="Organize and group raw materials, spare parts, packaging, and consumables"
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
              <Layers className="w-5 h-5" />
            </div>
            <div>
              <h1 className="text-xl font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>Categories</h1>
              <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Total {totalCount} categories registered</p>
            </div>
          </div>

          <button
            type="button"
            onClick={handleOpenAdd}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl font-bold text-sm shadow-lg transition-colors"
            style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
          >
            <Plus className="w-4 h-4" />
            <span>Add Category</span>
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
              placeholder="Search category name or description..."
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
              value={
                params.isActive === undefined ? '' : params.isActive ? 'active' : 'inactive'
              }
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
          data={categories}
          isLoading={isLoading}
          totalCount={totalCount}
          page={params.page || 1}
          pageSize={params.pageSize || 10}
          sortBy={params.sortBy}
          sortDescending={params.sortDescending}
          onPageChange={(page) => setParams((prev) => ({ ...prev, page }))}
          onSortChange={handleSortChange}
          emptyMessage="No material categories found."
          renderMobileCard={(cat) => (
            <div
              className="p-4 rounded-xl space-y-3"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
            >
              <div className="flex items-start justify-between">
                <div>
                  <div className="font-bold text-base" style={{ color: 'var(--text-primary)' }}>{cat.name}</div>
                  {cat.description && (
                    <div className="text-xs mt-0.5" style={{ color: 'var(--text-muted)' }}>{cat.description}</div>
                  )}
                </div>
                <StatusBadge isActive={cat.isActive} />
              </div>

              <div
                className="pt-2 flex items-center justify-between text-xs"
                style={{ borderTop: '1px solid var(--border-base)', color: 'var(--text-muted)' }}
              >
                <span>{new Date(cat.createdAt).toLocaleDateString()}</span>
                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={() => handleOpenEdit(cat)}
                    className="p-1.5 rounded-lg"
                    style={{ background: 'var(--bg-elevated)', color: 'var(--color-info)' }}
                  >
                    <Edit3 className="w-3.5 h-3.5" />
                  </button>
                  <button
                    type="button"
                    onClick={() => setConfirmItem(cat)}
                    className="p-1.5 rounded-lg"
                    style={{
                      background: 'var(--bg-elevated)',
                      color: cat.isActive ? 'var(--color-danger)' : 'var(--color-success)',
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
        title={editingItem ? 'Edit Category' : 'Add New Category'}
        subtitle={
          editingItem
            ? `Editing category details for ${editingItem.name}`
            : 'Register a new classification for inventory materials'
        }
        error={formError}
        isLoading={isSubmitting}
        submitText={editingItem ? 'Save Changes' : 'Create Category'}
        onClose={() => setIsModalOpen(false)}
        onSubmit={handleFormSubmit}
      >
        <div className="space-y-4">
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
              Category Name <span style={{ color: 'var(--color-info)' }}>*</span>
            </label>
            <input
              type="text"
              required
              maxLength={150}
              placeholder="e.g. Raw Material, Packaging, Spare Parts"
              value={formData.name}
              onChange={(e) => setFormData((prev) => ({ ...prev, name: e.target.value }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm focus:outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>

          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
              Description (Optional)
            </label>
            <textarea
              rows={3}
              maxLength={500}
              placeholder="Brief description of the material category..."
              value={formData.description}
              onChange={(e) => setFormData((prev) => ({ ...prev, description: e.target.value }))}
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
        title={confirmItem?.isActive ? 'Deactivate Category' : 'Activate Category'}
        message={
          confirmItem?.isActive
            ? `Are you sure you want to deactivate "${confirmItem?.name}"? Inactive categories cannot be selected for new materials.`
            : `Are you sure you want to re-activate "${confirmItem?.name}"? It will become available for new material assignments.`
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
