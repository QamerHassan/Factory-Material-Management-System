'use client';

import React, { useState, useEffect, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { DataTable, Column } from '@/components/common/DataTable';
import { FormModal } from '@/components/common/FormModal';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { StatusBadge } from '@/components/common/StatusBadge';
import { SearchableSelect } from '@/components/common/SearchableSelect';
import { useLookups } from '@/hooks/useLookups';
import { masterDataApi } from '@/lib/masterDataApi';
import { Material, MaterialFilterParams } from '@/types/masterData';
import { Plus, Search, Edit3, Power, Boxes, AlertTriangle } from 'lucide-react';
import { AxiosError } from 'axios';

export default function MaterialsPage() {
  const [materials, setMaterials] = useState<Material[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [isLoading, setIsLoading] = useState(true);

  const { categories, units, refresh: refreshLookups } = useLookups();

  const [params, setParams] = useState<MaterialFilterParams>({
    page: 1,
    pageSize: 10,
    search: '',
    sortBy: 'createdAt',
    sortDescending: true,
  });

  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingItem, setEditingItem] = useState<Material | null>(null);
  const [formData, setFormData] = useState({
    materialCode: '',
    name: '',
    description: '',
    categoryId: '',
    unitId: '',
    minimumStock: 0,
    maximumStock: '' as string | number,
  });
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [confirmItem, setConfirmItem] = useState<Material | null>(null);
  const [isStatusSubmitting, setIsStatusSubmitting] = useState(false);

  const fetchMaterials = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await masterDataApi.materials.getAll(params);
      setMaterials(data.items);
      setTotalCount(data.totalCount);
    } catch (err) {
      console.error('Failed to load materials:', err);
    } finally {
      setIsLoading(false);
    }
  }, [params]);

  useEffect(() => {
    fetchMaterials();
  }, [fetchMaterials]);

  const handleSearchChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setParams((prev) => ({ ...prev, search: e.target.value, page: 1 }));
  };

  const handleCategoryFilterChange = (categoryId: string) => {
    setParams((prev) => ({
      ...prev,
      categoryId: categoryId === '' ? undefined : categoryId,
      page: 1,
    }));
  };

  const handleLowStockFilterToggle = () => {
    setParams((prev) => ({
      ...prev,
      lowStock: prev.lowStock ? undefined : true,
      page: 1,
    }));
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
    setFormData({
      materialCode: '',
      name: '',
      description: '',
      categoryId: categories[0]?.id || '',
      unitId: units[0]?.id || '',
      minimumStock: 0,
      maximumStock: '',
    });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleOpenEdit = (item: Material) => {
    setEditingItem(item);
    setFormData({
      materialCode: item.materialCode,
      name: item.name,
      description: item.description || '',
      categoryId: item.categoryId,
      unitId: item.unitId,
      minimumStock: item.minimumStock,
      maximumStock: item.maximumStock !== null && item.maximumStock !== undefined ? item.maximumStock : '',
    });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleFormSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim() || !formData.categoryId || !formData.unitId) {
      setFormError('Please fill in all required fields.');
      return;
    }

    if (!editingItem && !formData.materialCode.trim()) {
      setFormError('Material Code is required.');
      return;
    }

    const minStock = Number(formData.minimumStock);
    const maxStock = formData.maximumStock !== '' ? Number(formData.maximumStock) : undefined;

    if (minStock < 0) {
      setFormError('Minimum stock must be 0 or greater.');
      return;
    }

    if (maxStock !== undefined && maxStock < minStock) {
      setFormError('Maximum stock must be greater than or equal to minimum stock.');
      return;
    }

    setIsSubmitting(true);
    setFormError(null);

    try {
      if (editingItem) {
        await masterDataApi.materials.update(editingItem.id, {
          name: formData.name,
          description: formData.description,
          categoryId: formData.categoryId,
          unitId: formData.unitId,
          minimumStock: minStock,
          maximumStock: maxStock,
        });
      } else {
        await masterDataApi.materials.create({
          materialCode: formData.materialCode,
          name: formData.name,
          description: formData.description,
          categoryId: formData.categoryId,
          unitId: formData.unitId,
          minimumStock: minStock,
          maximumStock: maxStock,
        });
      }
      setIsModalOpen(false);
      fetchMaterials();
      refreshLookups();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string; details?: string[] }>;
      const msg =
        axiosErr.response?.data?.message ||
        (Array.isArray(axiosErr.response?.data?.details)
          ? axiosErr.response?.data?.details.join(', ')
          : 'Failed to save material.');
      setFormError(msg);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleToggleStatus = async () => {
    if (!confirmItem) return;
    setIsStatusSubmitting(true);
    try {
      await masterDataApi.materials.updateStatus(confirmItem.id, !confirmItem.isActive);
      setConfirmItem(null);
      fetchMaterials();
      refreshLookups();
    } catch (err: unknown) {
      console.error('Failed to change material status:', err);
    } finally {
      setIsStatusSubmitting(false);
    }
  };

  const columns: Column<Material>[] = [
    {
      header: 'Code',
      key: 'materialCode',
      sortable: true,
      render: (item) => (
        <span
          className="font-mono text-xs font-bold px-2 py-1 rounded"
          style={{
            background: 'var(--bg-elevated)',
            color: 'var(--color-primary)',
            border: '1px solid var(--border-base)',
          }}
        >
          {item.materialCode}
        </span>
      ),
    },
    {
      header: 'Material Name',
      key: 'name',
      sortable: true,
      render: (item) => (
        <div>
          <div className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.name}</div>
          {item.description && (
            <div className="text-xs truncate max-w-xs" style={{ color: 'var(--text-secondary)' }}>{item.description}</div>
          )}
        </div>
      ),
    },
    {
      header: 'Category',
      key: 'categoryName',
      render: (item) => (
        <span
          className="text-xs px-2.5 py-0.5 rounded-full font-medium"
          style={{
            background: 'var(--bg-elevated)',
            color: 'var(--text-secondary)',
            border: '1px solid var(--border-base)',
          }}
        >
          {item.categoryName}
        </span>
      ),
    },
    {
      header: 'Stock Levels',
      key: 'currentStock',
      sortable: true,
      render: (item) => (
        <div className="space-y-1">
          <div className="flex items-center gap-2">
            <span
              className="font-mono text-sm font-bold"
              style={{ color: item.isLowStock ? 'var(--color-danger)' : 'var(--color-success)' }}
            >
              {item.currentStock.toLocaleString()}
            </span>
            <span className="text-[10px] font-bold uppercase" style={{ color: 'var(--text-muted)' }}>
              {item.unitAbbreviation}
            </span>
            {item.isLowStock && <StatusBadge isLowStock />}
          </div>
          <div className="text-[11px] font-mono" style={{ color: 'var(--text-muted)' }}>
            Min: {item.minimumStock} {item.maximumStock ? `| Max: ${item.maximumStock}` : ''}
          </div>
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
      header: 'Actions',
      key: 'actions',
      className: 'text-right',
      render: (item) => (
        <div className="flex items-center justify-end gap-2">
          <button
            type="button"
            onClick={() => handleOpenEdit(item)}
            className="p-1.5 rounded-lg transition-colors hover:text-[var(--color-primary)] hover:bg-[var(--bg-elevated)]"
            style={{ color: 'var(--text-secondary)' }}
            title="Edit material"
          >
            <Edit3 className="w-4 h-4" />
          </button>
          <button
            type="button"
            onClick={() => setConfirmItem(item)}
            className="p-1.5 rounded-lg transition-colors hover:bg-[var(--bg-elevated)]"
            style={{
              color: item.isActive ? 'var(--color-danger)' : 'var(--color-success)',
            }}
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
      pageTitle="Material Catalog"
      pageSubtitle="Catalog master items, stock thresholds, and unit of measure definitions"
    >
      <div className="space-y-6">
        {/* Action Header */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <div
              className="p-2.5 rounded-xl"
              style={{
                background: 'rgba(6, 182, 212, 0.1)',
                border: '1px solid rgba(6, 182, 212, 0.3)',
                color: 'var(--color-primary)',
              }}
            >
              <Boxes className="w-5 h-5" />
            </div>
            <div>
              <h1 className="text-xl font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>Material Catalog</h1>
              <p className="text-xs" style={{ color: 'var(--text-secondary)' }}>Total {totalCount} materials registered</p>
            </div>
          </div>

          <button
            type="button"
            onClick={handleOpenAdd}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl font-bold text-sm shadow-md transition-colors"
            style={{
              background: 'var(--color-primary)',
              color: 'var(--color-primary-fg)',
            }}
          >
            <Plus className="w-4 h-4" />
            <span>Add Material</span>
          </button>
        </div>

        {/* Filter Bar */}
        <div
          className="p-3.5 rounded-2xl flex flex-wrap items-center justify-between gap-3"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          <div className="flex flex-wrap items-center gap-3 flex-1 min-w-[280px]">
            <div className="relative w-full sm:w-64">
              <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
              <input
                type="text"
                placeholder="Search code, name, description..."
                value={params.search || ''}
                onChange={handleSearchChange}
                className="w-full pl-9 pr-4 py-2 rounded-xl text-xs outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              />
            </div>

            <select
              value={params.categoryId || ''}
              onChange={(e) => handleCategoryFilterChange(e.target.value)}
              className="px-3 py-2 rounded-xl text-xs outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-primary)',
              }}
            >
              <option value="">All Categories</option>
              {categories.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </select>

            <select
              value={
                params.isActive === undefined ? '' : params.isActive ? 'active' : 'inactive'
              }
              onChange={(e) => handleStatusFilterChange(e.target.value)}
              className="px-3 py-2 rounded-xl text-xs outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-primary)',
              }}
            >
              <option value="">All Statuses</option>
              <option value="active">Active Only</option>
              <option value="inactive">Inactive Only</option>
            </select>
          </div>

          <button
            type="button"
            onClick={handleLowStockFilterToggle}
            className="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-semibold border transition-colors"
            style={
              params.lowStock
                ? {
                    background: 'rgba(244, 63, 94, 0.15)',
                    color: 'var(--color-danger)',
                    border: '1px solid rgba(244, 63, 94, 0.35)',
                  }
                : {
                    background: 'var(--input-bg)',
                    color: 'var(--text-secondary)',
                    border: '1px solid var(--border-base)',
                  }
            }
          >
            <AlertTriangle className="w-3.5 h-3.5" style={{ color: 'var(--color-danger)' }} />
            <span>Low Stock Only</span>
          </button>
        </div>

        {/* Data Table */}
        <DataTable
          columns={columns}
          data={materials}
          isLoading={isLoading}
          totalCount={totalCount}
          page={params.page || 1}
          pageSize={params.pageSize || 10}
          sortBy={params.sortBy}
          sortDescending={params.sortDescending}
          onPageChange={(page) => setParams((prev) => ({ ...prev, page }))}
          onSortChange={handleSortChange}
          emptyMessage="No materials found matching criteria."
          renderMobileCard={(mat) => (
            <div
              className="p-4 rounded-xl space-y-3"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
            >
              <div className="flex items-start justify-between">
                <div>
                  <span
                    className="font-mono text-xs font-bold px-2 py-0.5 rounded"
                    style={{
                      background: 'var(--bg-elevated)',
                      color: 'var(--color-primary)',
                      border: '1px solid var(--border-base)',
                    }}
                  >
                    {mat.materialCode}
                  </span>
                  <div className="font-bold text-base mt-1" style={{ color: 'var(--text-primary)' }}>{mat.name}</div>
                  <div className="text-xs mt-0.5" style={{ color: 'var(--text-secondary)' }}>{mat.categoryName}</div>
                </div>
                <StatusBadge isActive={mat.isActive} />
              </div>

              <div
                className="p-3 rounded-lg flex items-center justify-between text-xs font-mono"
                style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)' }}
              >
                <div>
                  <span style={{ color: 'var(--text-muted)' }}>Current Stock: </span>
                  <span
                    className="font-bold"
                    style={{ color: mat.isLowStock ? 'var(--color-danger)' : 'var(--color-success)' }}
                  >
                    {mat.currentStock} {mat.unitAbbreviation}
                  </span>
                </div>
                <div style={{ color: 'var(--text-secondary)' }}>
                  Min: {mat.minimumStock} {mat.maximumStock ? `| Max: ${mat.maximumStock}` : ''}
                </div>
              </div>

              <div
                className="pt-2 flex items-center justify-between text-xs"
                style={{ borderTop: '1px solid var(--border-base)', color: 'var(--text-secondary)' }}
              >
                <span>{new Date(mat.createdAt).toLocaleDateString()}</span>
                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={() => handleOpenEdit(mat)}
                    className="p-1.5 rounded-lg"
                    style={{ background: 'var(--bg-elevated)', color: 'var(--color-primary)' }}
                  >
                    <Edit3 className="w-3.5 h-3.5" />
                  </button>
                  <button
                    type="button"
                    onClick={() => setConfirmItem(mat)}
                    className="p-1.5 rounded-lg"
                    style={{
                      background: 'var(--bg-elevated)',
                      color: mat.isActive ? 'var(--color-danger)' : 'var(--color-success)',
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
        title={editingItem ? 'Edit Material' : 'Add New Material'}
        subtitle={
          editingItem
            ? `Editing catalog parameters for ${editingItem.materialCode}`
            : 'Register a new catalog item with automated initial inventory stock'
        }
        error={formError}
        isLoading={isSubmitting}
        submitText={editingItem ? 'Save Changes' : 'Create Material'}
        onClose={() => setIsModalOpen(false)}
        onSubmit={handleFormSubmit}
      >
        <div className="space-y-4">
          {!editingItem && (
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                Material Code <span style={{ color: 'var(--color-primary)' }}>*</span>
              </label>
              <input
                type="text"
                required
                maxLength={50}
                placeholder="e.g. RM-STEEL-001, SP-BEAR-005"
                value={formData.materialCode}
                onChange={(e) =>
                  setFormData((prev) => ({ ...prev, materialCode: e.target.value.toUpperCase() }))
                }
                className="w-full px-3.5 py-2.5 rounded-xl text-sm font-mono uppercase outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              />
            </div>
          )}

          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-secondary)' }}>
              Material Name <span style={{ color: 'var(--color-primary)' }}>*</span>
            </label>
            <input
              type="text"
              required
              maxLength={150}
              placeholder="e.g. Structural Steel Sheet 2mm"
              value={formData.name}
              onChange={(e) => setFormData((prev) => ({ ...prev, name: e.target.value }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-primary)',
              }}
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <SearchableSelect
              label="Category"
              required
              options={categories}
              value={formData.categoryId}
              onChange={(val) => setFormData((prev) => ({ ...prev, categoryId: val }))}
              placeholder="Select category..."
            />

            <SearchableSelect
              label="Unit of Measure"
              required
              options={units}
              value={formData.unitId}
              onChange={(val) => setFormData((prev) => ({ ...prev, unitId: val }))}
              placeholder="Select unit..."
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                Minimum Stock Level <span style={{ color: 'var(--color-primary)' }}>*</span>
              </label>
              <input
                type="number"
                min="0"
                step="any"
                required
                value={formData.minimumStock}
                onChange={(e) =>
                  setFormData((prev) => ({ ...prev, minimumStock: Number(e.target.value) }))
                }
                className="w-full px-3.5 py-2.5 rounded-xl text-sm font-mono outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              />
              <span className="text-[10px] mt-1 block" style={{ color: 'var(--text-muted)' }}>
                Alert triggered when stock falls below this value.
              </span>
            </div>

            <div>
              <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-secondary)' }}>
                Maximum Stock Level (Optional)
              </label>
              <input
                type="number"
                min="0"
                step="any"
                placeholder="Optional ceiling limit"
                value={formData.maximumStock}
                onChange={(e) =>
                  setFormData((prev) => ({
                    ...prev,
                    maximumStock: e.target.value === '' ? '' : Number(e.target.value),
                  }))
                }
                className="w-full px-3.5 py-2.5 rounded-xl text-sm font-mono outline-none"
                style={{
                  background: 'var(--input-bg)',
                  border: '1px solid var(--border-base)',
                  color: 'var(--text-primary)',
                }}
              />
            </div>
          </div>

          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-secondary)' }}>
              Description (Optional)
            </label>
            <textarea
              rows={3}
              maxLength={500}
              placeholder="Technical specifications, dimensions, grade..."
              value={formData.description}
              onChange={(e) => setFormData((prev) => ({ ...prev, description: e.target.value }))}
              className="w-full px-3.5 py-2.5 rounded-xl text-sm outline-none"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--border-base)',
                color: 'var(--text-primary)',
              }}
            />
          </div>
        </div>
      </FormModal>

      {/* Status Confirm Dialog */}
      <ConfirmDialog
        isOpen={!!confirmItem}
        title={confirmItem?.isActive ? 'Deactivate Material' : 'Activate Material'}
        message={
          confirmItem?.isActive
            ? `Are you sure you want to deactivate "${confirmItem?.name}" (${confirmItem?.materialCode})? Inactive materials cannot be selected for new requests.`
            : `Are you sure you want to re-activate "${confirmItem?.name}" (${confirmItem?.materialCode})?`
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
