'use client';

import React, { useState, useEffect, useCallback } from 'react';
import { AppShell } from '@/components/layout/AppShell';
import { DataTable, Column } from '@/components/common/DataTable';
import { FormModal } from '@/components/common/FormModal';
import { masterDataApi } from '@/lib/masterDataApi';
import { Unit, PaginationParams } from '@/types/masterData';
import { Plus, Search, Edit3, Ruler } from 'lucide-react';
import { AxiosError } from 'axios';

export default function UnitsPage() {
  const [units, setUnits] = useState<Unit[]>([]);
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
  const [editingItem, setEditingItem] = useState<Unit | null>(null);
  const [formData, setFormData] = useState({ name: '', abbreviation: '' });
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const fetchUnits = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await masterDataApi.units.getAll(params);
      setUnits(data.items);
      setTotalCount(data.totalCount);
    } catch (err) {
      console.error('Failed to load units:', err);
    } finally {
      setIsLoading(false);
    }
  }, [params]);

  useEffect(() => {
    fetchUnits();
  }, [fetchUnits]);

  const handleSearchChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setParams((prev) => ({ ...prev, search: e.target.value, page: 1 }));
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
    setFormData({ name: '', abbreviation: '' });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleOpenEdit = (item: Unit) => {
    setEditingItem(item);
    setFormData({ name: item.name, abbreviation: item.abbreviation });
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleFormSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.name.trim() || !formData.abbreviation.trim()) {
      setFormError('Name and abbreviation are required.');
      return;
    }

    setIsSubmitting(true);
    setFormError(null);

    try {
      if (editingItem) {
        await masterDataApi.units.update(editingItem.id, formData);
      } else {
        await masterDataApi.units.create(formData);
      }
      setIsModalOpen(false);
      fetchUnits();
    } catch (err: unknown) {
      const axiosErr = err as AxiosError<{ message?: string; details?: string[] }>;
      const msg =
        axiosErr.response?.data?.message ||
        (Array.isArray(axiosErr.response?.data?.details)
          ? axiosErr.response?.data?.details.join(', ')
          : 'Failed to save unit.');
      setFormError(msg);
    } finally {
      setIsSubmitting(false);
    }
  };

  const columns: Column<Unit>[] = [
    {
      header: 'Unit Name',
      key: 'name',
      sortable: true,
      render: (item) => <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{item.name}</span>,
    },
    {
      header: 'Abbreviation',
      key: 'abbreviation',
      sortable: true,
      render: (item) => (
        <span
          className="text-xs px-2.5 py-1 rounded-md font-mono font-bold"
          style={{
            background: 'var(--bg-elevated)',
            color: 'var(--color-info)',
            border: '1px solid var(--border-base)',
          }}
        >
          {item.abbreviation}
        </span>
      ),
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
        <div className="flex items-center justify-end">
          <button
            type="button"
            onClick={() => handleOpenEdit(item)}
            className="p-1.5 rounded-lg transition-colors"
            style={{ color: 'var(--text-muted)' }}
            title="Edit unit"
          >
            <Edit3 className="w-4 h-4" />
          </button>
        </div>
      ),
    },
  ];

  return (
    <AppShell
      allowedRoles={['ADMIN']}
      pageTitle="Units of Measure"
      pageSubtitle="Standard measurement units for inventory tracking (KG, PCS, LTR, etc.)"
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
              <Ruler className="w-5 h-5" />
            </div>
            <div>
              <h1 className="text-xl font-bold tracking-tight" style={{ color: 'var(--text-primary)' }}>Units of Measure</h1>
              <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Total {totalCount} units configured</p>
            </div>
          </div>

          <button
            type="button"
            onClick={handleOpenAdd}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl font-bold text-sm shadow-lg transition-colors"
            style={{ background: 'var(--color-primary)', color: 'var(--color-primary-foreground)' }}
          >
            <Plus className="w-4 h-4" />
            <span>Add Unit</span>
          </button>
        </div>

        {/* Filter Bar */}
        <div
          className="p-3 rounded-2xl flex items-center justify-between"
          style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
        >
          <div className="relative w-full sm:w-80">
            <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
            <input
              type="text"
              placeholder="Search unit name or abbreviation..."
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
        </div>

        {/* Data Table */}
        <DataTable
          columns={columns}
          data={units}
          isLoading={isLoading}
          totalCount={totalCount}
          page={params.page || 1}
          pageSize={params.pageSize || 10}
          sortBy={params.sortBy}
          sortDescending={params.sortDescending}
          onPageChange={(page) => setParams((prev) => ({ ...prev, page }))}
          onSortChange={handleSortChange}
          emptyMessage="No units of measure found."
          renderMobileCard={(unit) => (
            <div
              className="p-4 rounded-xl space-y-3"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}
            >
              <div className="flex items-center justify-between">
                <div>
                  <div className="font-bold text-base" style={{ color: 'var(--text-primary)' }}>{unit.name}</div>
                  <div className="text-xs font-mono mt-0.5" style={{ color: 'var(--text-muted)' }}>
                    {new Date(unit.createdAt).toLocaleDateString()}
                  </div>
                </div>
                <span
                  className="text-xs px-2.5 py-1 rounded-md font-mono font-bold"
                  style={{
                    background: 'var(--bg-elevated)',
                    color: 'var(--color-info)',
                    border: '1px solid var(--border-base)',
                  }}
                >
                  {unit.abbreviation}
                </span>
              </div>

              <div
                className="pt-2 flex items-center justify-end"
                style={{ borderTop: '1px solid var(--border-base)' }}
              >
                <button
                  type="button"
                  onClick={() => handleOpenEdit(unit)}
                  className="p-1.5 rounded-lg"
                  style={{ background: 'var(--bg-elevated)', color: 'var(--color-info)' }}
                >
                  <Edit3 className="w-3.5 h-3.5" />
                </button>
              </div>
            </div>
          )}
        />
      </div>

      {/* Add / Edit Form Modal */}
      <FormModal
        isOpen={isModalOpen}
        title={editingItem ? 'Edit Unit' : 'Add New Unit'}
        subtitle={
          editingItem
            ? `Editing measurement unit: ${editingItem.name}`
            : 'Register a new unit of measurement'
        }
        error={formError}
        isLoading={isSubmitting}
        submitText={editingItem ? 'Save Changes' : 'Create Unit'}
        onClose={() => setIsModalOpen(false)}
        onSubmit={handleFormSubmit}
      >
        <div className="space-y-4">
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wider mb-1.5" style={{ color: 'var(--text-muted)' }}>
              Unit Name <span style={{ color: 'var(--color-info)' }}>*</span>
            </label>
            <input
              type="text"
              required
              maxLength={100}
              placeholder="e.g. Kilogram, Pieces, Metric Ton"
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
              Abbreviation <span style={{ color: 'var(--color-info)' }}>*</span>
            </label>
            <input
              type="text"
              required
              maxLength={20}
              placeholder="e.g. KG, PCS, TON"
              value={formData.abbreviation}
              onChange={(e) =>
                setFormData((prev) => ({ ...prev, abbreviation: e.target.value.toUpperCase() }))
              }
              className="w-full px-3.5 py-2.5 rounded-xl text-sm font-mono focus:outline-none uppercase"
              style={{
                background: 'var(--input-bg)',
                border: '1px solid var(--input-border)',
                color: 'var(--input-text)',
              }}
            />
          </div>
        </div>
      </FormModal>
    </AppShell>
  );
}
