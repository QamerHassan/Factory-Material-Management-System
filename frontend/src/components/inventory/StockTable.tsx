'use client';

import React, { useState, useEffect, useCallback } from 'react';
import Link from 'next/link';
import { PagedStockResult, StockFilterParams } from '@/types/inventory';
import { inventoryApi } from '@/lib/inventoryApi';
import { masterDataApi } from '@/lib/masterDataApi';
import StockStatusBadge from './StockStatusBadge';
import {
  Search,
  Filter,
  ArrowUpDown,
  ChevronLeft,
  ChevronRight,
  ExternalLink,
  Package,
  Layers,
  RefreshCw,
} from 'lucide-react';

interface Props {
  rolePathPrefix?: string; // e.g. "/admin/inventory" or "/manager/inventory". If undefined, read-only!
  title?: string;
  subtitle?: string;
}

export default function StockTable({ rolePathPrefix, title = 'Material Stock Inventory', subtitle }: Props) {
  const [data, setData] = useState<PagedStockResult>({ items: [], totalCount: 0, page: 1, pageSize: 20 });
  const [loading, setLoading] = useState(true);
  const [categories, setCategories] = useState<{ id: string; name: string }[]>([]);

  // Filter state
  const [search, setSearch] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [status, setStatus] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [sortBy, setSortBy] = useState('materialCode');
  const [sortDescending, setSortDescending] = useState(false);

  // Load categories
  useEffect(() => {
    masterDataApi.lookups.getCategories().then((res) => {
      if (Array.isArray(res)) setCategories(res);
      else if (res && (res as any).items) setCategories((res as any).items);
    }).catch(() => {});
  }, []);

  const loadStock = useCallback(async () => {
    setLoading(true);
    try {
      const params: StockFilterParams = {
        search: search.trim() || undefined,
        categoryId: categoryId || undefined,
        status: status || undefined,
        page,
        pageSize,
        sortBy,
        sortDescending,
      };
      const res = await inventoryApi.getStockList(params);
      setData(res);
    } catch (err) {
      console.error('Failed to load stock list:', err);
    } finally {
      setLoading(false);
    }
  }, [search, categoryId, status, page, pageSize, sortBy, sortDescending]);

  useEffect(() => {
    loadStock();
  }, [loadStock]);

  const handleSort = (field: string) => {
    if (sortBy === field) {
      setSortDescending(!sortDescending);
    } else {
      setSortBy(field);
      setSortDescending(false);
    }
    setPage(1);
  };

  const totalPages = Math.ceil(data.totalCount / pageSize) || 1;

  return (
    <div className="space-y-6">
      {/* Header bar */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight flex items-center gap-2.5" style={{ color: 'var(--text-primary)' }}>
            <Package className="w-6 h-6 text-amber-500" />
            {title}
          </h1>
          {subtitle && <p className="text-sm mt-1" style={{ color: 'var(--text-secondary)' }}>{subtitle}</p>}
        </div>
        <button
          onClick={loadStock}
          disabled={loading}
          className="inline-flex items-center gap-2 px-3 py-1.5 text-xs font-medium rounded-lg transition"
          style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
        >
          <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin' : ''}`} />
          Refresh
        </button>
      </div>

      {/* Filter toolbar */}
      <div className="p-4 rounded-xl shadow-sm grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        {/* Search */}
        <div className="relative">
          <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
          <input
            type="text"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
            placeholder="Search code or name..."
            className="w-full pl-9 pr-3 py-2 text-sm rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          />
        </div>

        {/* Category filter */}
        <div className="relative">
          <Layers className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
          <select
            value={categoryId}
            onChange={(e) => {
              setCategoryId(e.target.value);
              setPage(1);
            }}
            className="w-full pl-9 pr-3 py-2 text-sm rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          >
            <option value="">All Categories</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </div>

        {/* Status filter */}
        <div className="relative">
          <Filter className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2" style={{ color: 'var(--text-muted)' }} />
          <select
            value={status}
            onChange={(e) => {
              setStatus(e.target.value);
              setPage(1);
            }}
            className="w-full pl-9 pr-3 py-2 text-sm rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          >
            <option value="">All Statuses</option>
            <option value="OK">Optimal (OK)</option>
            <option value="LOW">Low Stock</option>
            <option value="OUT_OF_STOCK">Out of Stock</option>
            <option value="OVERSTOCK">Overstock</option>
          </select>
        </div>

        {/* Page Size */}
        <div className="flex items-center justify-end gap-2 text-sm" style={{ color: 'var(--text-secondary)' }}>
          <span>Show:</span>
          <select
            value={pageSize}
            onChange={(e) => {
              setPageSize(Number(e.target.value));
              setPage(1);
            }}
            className="px-2.5 py-1.5 text-sm rounded-lg focus:outline-none transition"
            style={{ background: 'var(--input-bg)', border: '1px solid var(--input-border)', color: 'var(--input-text)' }}
          >
            <option value="10">10</option>
            <option value="20">20</option>
            <option value="50">50</option>
            <option value="100">100</option>
          </select>
        </div>
      </div>

      {/* Table view */}
      <div className="overflow-hidden rounded-xl shadow-sm" style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)' }}>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase tracking-wider border-b" style={{ background: 'var(--bg-elevated)', color: 'var(--text-secondary)', borderColor: 'var(--border-base)' }}>
              <tr>
                <th
                  onClick={() => handleSort('materialCode')}
                  className="px-4 py-3.5 font-semibold cursor-pointer transition hover:opacity-80"
                >
                  <div className="flex items-center gap-1.5">
                    Material Code
                    <ArrowUpDown className="w-3 h-3" style={{ color: 'var(--text-muted)' }} />
                  </div>
                </th>
                <th
                  onClick={() => handleSort('name')}
                  className="px-4 py-3.5 font-semibold cursor-pointer transition hover:opacity-80"
                >
                  <div className="flex items-center gap-1.5">
                    Name
                    <ArrowUpDown className="w-3 h-3" style={{ color: 'var(--text-muted)' }} />
                  </div>
                </th>
                <th className="px-4 py-3.5 font-semibold">Category</th>
                <th
                  onClick={() => handleSort('quantity')}
                  className="px-4 py-3.5 font-semibold text-right cursor-pointer transition hover:opacity-80"
                >
                  <div className="flex items-center justify-end gap-1.5">
                    On Hand
                    <ArrowUpDown className="w-3 h-3" style={{ color: 'var(--text-muted)' }} />
                  </div>
                </th>
                <th className="px-3 py-3.5 font-semibold text-right text-amber-600 dark:text-amber-400">Reserved</th>
                <th className="px-3 py-3.5 font-semibold text-right text-emerald-600 dark:text-emerald-400">Available</th>
                <th className="px-4 py-3.5 font-semibold text-right">Min / Max</th>
                <th
                  onClick={() => handleSort('status')}
                  className="px-4 py-3.5 font-semibold text-center cursor-pointer transition hover:opacity-80"
                >
                  <div className="flex items-center justify-center gap-1.5">
                    Status
                    <ArrowUpDown className="w-3 h-3" style={{ color: 'var(--text-muted)' }} />
                  </div>
                </th>
                <th
                  onClick={() => handleSort('lastmovementat')}
                  className="px-4 py-3.5 font-semibold text-right cursor-pointer transition hover:opacity-80"
                >
                  <div className="flex items-center justify-end gap-1.5">
                    Last Movement
                    <ArrowUpDown className="w-3 h-3" style={{ color: 'var(--text-muted)' }} />
                  </div>
                </th>
                {rolePathPrefix && <th className="px-4 py-3.5 font-semibold text-center">Action</th>}
              </tr>
            </thead>
            <tbody className="divide-y font-normal" style={{ borderColor: 'var(--border-base)' }}>
              {loading ? (
                <tr>
                  <td colSpan={rolePathPrefix ? 10 : 9} className="px-4 py-12 text-center" style={{ color: 'var(--text-muted)' }}>
                    <div className="flex flex-col items-center justify-center gap-2">
                      <RefreshCw className="w-6 h-6 animate-spin text-amber-500" />
                      <span>Loading inventory data...</span>
                    </div>
                  </td>
                </tr>
              ) : data.items.length === 0 ? (
                <tr>
                  <td colSpan={rolePathPrefix ? 10 : 9} className="px-4 py-12 text-center" style={{ color: 'var(--text-muted)' }}>
                    <div className="flex flex-col items-center justify-center gap-1.5">
                      <Package className="w-8 h-8 mb-1" style={{ color: 'var(--text-muted)' }} />
                      <p className="font-medium" style={{ color: 'var(--text-secondary)' }}>No materials match the filter criteria.</p>
                      <p className="text-xs" style={{ color: 'var(--text-muted)' }}>Try adjusting search term or status filter.</p>
                    </div>
                  </td>
                </tr>
              ) : (
                data.items.map((item) => (
                  <tr key={item.materialId} className="transition" style={{ color: 'var(--text-secondary)' }}>
                    <td className="px-4 py-3.5 font-mono font-medium text-amber-600 dark:text-amber-400 whitespace-nowrap">
                      {item.materialCode}
                    </td>
                    <td className="px-4 py-3.5 font-medium" style={{ color: 'var(--text-primary)' }}>
                      <div>{item.materialName}</div>
                      {!item.isActive && (
                        <span className="text-[10px] px-1.5 py-0.5 rounded" style={{ background: 'var(--bg-elevated)', color: 'var(--text-muted)' }}>
                          Inactive
                        </span>
                      )}
                    </td>
                    <td className="px-4 py-3.5 whitespace-nowrap" style={{ color: 'var(--text-secondary)' }}>{item.categoryName}</td>
                    <td className="px-4 py-3.5 text-right font-mono font-semibold whitespace-nowrap" style={{ color: 'var(--text-primary)' }}>
                      <span>{Number(item.quantityOnHand).toLocaleString(undefined, { minimumFractionDigits: 3, maximumFractionDigits: 3 })}</span>{' '}
                      <span className="text-xs font-normal" style={{ color: 'var(--text-muted)' }}>{item.unitAbbreviation}</span>
                    </td>
                    <td className="px-3 py-3.5 text-right font-mono text-xs whitespace-nowrap" style={{ color: item.reservedQuantity > 0 ? 'var(--color-warning, #f59e0b)' : 'var(--text-muted)' }}>
                      {Number(item.reservedQuantity || 0).toLocaleString(undefined, { minimumFractionDigits: 3, maximumFractionDigits: 3 })}
                    </td>
                    <td className="px-3 py-3.5 text-right font-mono font-semibold text-xs whitespace-nowrap text-emerald-600 dark:text-emerald-400">
                      {Number(item.availableQuantity ?? (item.quantityOnHand - (item.reservedQuantity || 0))).toLocaleString(undefined, { minimumFractionDigits: 3, maximumFractionDigits: 3 })}
                    </td>
                    <td className="px-4 py-3.5 text-right text-xs font-mono whitespace-nowrap" style={{ color: 'var(--text-secondary)' }}>
                      <span>{Number(item.minimumStock).toFixed(0)}</span>
                      <span style={{ color: 'var(--text-muted)' }}> / </span>
                      <span>{item.maximumStock !== null ? Number(item.maximumStock).toFixed(0) : '—'}</span>
                    </td>
                    <td className="px-4 py-3.5 text-center whitespace-nowrap">
                      <StockStatusBadge status={item.status} />
                    </td>
                    <td className="px-4 py-3.5 text-right text-xs whitespace-nowrap font-mono" style={{ color: 'var(--text-muted)' }}>
                      {item.lastMovementAt ? new Date(item.lastMovementAt).toLocaleDateString() : '—'}
                    </td>
                    {rolePathPrefix && (
                      <td className="px-4 py-3.5 text-center whitespace-nowrap">
                        <Link
                          href={`${rolePathPrefix}/materials/${item.materialId}`}
                          className="inline-flex items-center gap-1 px-2.5 py-1 text-xs font-medium rounded transition"
                          style={{ background: 'var(--bg-elevated)', border: '1px solid var(--border-base)', color: 'var(--color-primary)' }}
                        >
                          <span>Ledger</span>
                          <ExternalLink className="w-3 h-3" />
                        </Link>
                      </td>
                    )}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>

        {/* Pagination footer */}
        <div className="px-4 py-3.5 border-t flex flex-col sm:flex-row items-center justify-between gap-3 text-xs" style={{ background: 'var(--bg-elevated)', borderColor: 'var(--border-base)', color: 'var(--text-secondary)' }}>
          <div>
            Showing{' '}
            <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>
              {data.totalCount === 0 ? 0 : (page - 1) * pageSize + 1}
            </span>{' '}
            to{' '}
            <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>
              {Math.min(page * pageSize, data.totalCount)}
            </span>{' '}
            of <span className="font-semibold" style={{ color: 'var(--text-primary)' }}>{data.totalCount}</span> materials
          </div>
          <div className="flex items-center gap-2">
            <button
              onClick={() => setPage((p) => Math.max(1, p - 1))}
              disabled={page <= 1 || loading}
              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded disabled:opacity-40 disabled:cursor-not-allowed transition"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              <ChevronLeft className="w-3.5 h-3.5" />
              Prev
            </button>
            <span className="px-2 font-mono" style={{ color: 'var(--text-secondary)' }}>
              Page {page} of {totalPages}
            </span>
            <button
              onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
              disabled={page >= totalPages || loading}
              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded disabled:opacity-40 disabled:cursor-not-allowed transition"
              style={{ background: 'var(--bg-surface)', border: '1px solid var(--border-base)', color: 'var(--text-primary)' }}
            >
              Next
              <ChevronRight className="w-3.5 h-3.5" />
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
