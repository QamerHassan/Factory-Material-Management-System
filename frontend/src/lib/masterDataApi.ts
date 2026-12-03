import { api } from './api';
import {
  Category,
  Unit,
  Material,
  Supplier,
  Vehicle,
  Driver,
  LookupItem,
  PagedResult,
  PaginationParams,
  MaterialFilterParams,
} from '@/types/masterData';
import { ApiResponse } from '@/types/auth';

// Helper to convert params object to query string
const toQueryString = (params?: Record<string, unknown>) => {
  if (!params) return '';
  const searchParams = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => {
    if (value !== undefined && value !== null && value !== '') {
      searchParams.append(key, String(value));
    }
  });
  const qs = searchParams.toString();
  return qs ? `?${qs}` : '';
};

export const masterDataApi = {
  // Categories
  categories: {
    getAll: async (params?: PaginationParams) => {
      const res = await api.get<ApiResponse<PagedResult<Category>>>(`/v1/categories${toQueryString(params as Record<string, unknown>)}`);
      return res.data.data;
    },
    getById: async (id: string) => {
      const res = await api.get<ApiResponse<Category>>(`/v1/categories/${id}`);
      return res.data.data;
    },
    create: async (data: { name: string; description?: string }) => {
      const res = await api.post<ApiResponse<Category>>('/v1/categories', data);
      return res.data.data;
    },
    update: async (id: string, data: { name: string; description?: string }) => {
      const res = await api.put<ApiResponse<Category>>(`/v1/categories/${id}`, data);
      return res.data.data;
    },
    updateStatus: async (id: string, isActive: boolean) => {
      const res = await api.patch<ApiResponse<Category>>(`/v1/categories/${id}/status`, { isActive });
      return res.data.data;
    },
  },

  // Units
  units: {
    getAll: async (params?: PaginationParams) => {
      const res = await api.get<ApiResponse<PagedResult<Unit>>>(`/v1/units${toQueryString(params as Record<string, unknown>)}`);
      return res.data.data;
    },
    getById: async (id: string) => {
      const res = await api.get<ApiResponse<Unit>>(`/v1/units/${id}`);
      return res.data.data;
    },
    create: async (data: { name: string; abbreviation: string }) => {
      const res = await api.post<ApiResponse<Unit>>('/v1/units', data);
      return res.data.data;
    },
    update: async (id: string, data: { name: string; abbreviation: string }) => {
      const res = await api.put<ApiResponse<Unit>>(`/v1/units/${id}`, data);
      return res.data.data;
    },
  },

  // Materials
  materials: {
    getAll: async (params?: MaterialFilterParams) => {
      const res = await api.get<ApiResponse<PagedResult<Material>>>(`/v1/materials${toQueryString(params as Record<string, unknown>)}`);
      return res.data.data;
    },
    getById: async (id: string) => {
      const res = await api.get<ApiResponse<Material>>(`/v1/materials/${id}`);
      return res.data.data;
    },
    create: async (data: {
      materialCode: string;
      name: string;
      description?: string;
      categoryId: string;
      unitId: string;
      minimumStock: number;
      maximumStock?: number;
    }) => {
      const res = await api.post<ApiResponse<Material>>('/v1/materials', data);
      return res.data.data;
    },
    update: async (
      id: string,
      data: {
        name: string;
        description?: string;
        categoryId: string;
        unitId: string;
        minimumStock: number;
        maximumStock?: number;
      }
    ) => {
      const res = await api.put<ApiResponse<Material>>(`/v1/materials/${id}`, data);
      return res.data.data;
    },
    updateStatus: async (id: string, isActive: boolean) => {
      const res = await api.patch<ApiResponse<Material>>(`/v1/materials/${id}/status`, { isActive });
      return res.data.data;
    },
  },

  // Suppliers
  suppliers: {
    getAll: async (params?: PaginationParams) => {
      const res = await api.get<ApiResponse<PagedResult<Supplier>>>(`/v1/suppliers${toQueryString(params as Record<string, unknown>)}`);
      return res.data.data;
    },
    getById: async (id: string) => {
      const res = await api.get<ApiResponse<Supplier>>(`/v1/suppliers/${id}`);
      return res.data.data;
    },
    create: async (data: {
      name: string;
      contactPerson?: string;
      phone?: string;
      email?: string;
      address?: string;
    }) => {
      const res = await api.post<ApiResponse<Supplier>>('/v1/suppliers', data);
      return res.data.data;
    },
    update: async (
      id: string,
      data: {
        name: string;
        contactPerson?: string;
        phone?: string;
        email?: string;
        address?: string;
      }
    ) => {
      const res = await api.put<ApiResponse<Supplier>>(`/v1/suppliers/${id}`, data);
      return res.data.data;
    },
    updateStatus: async (id: string, isActive: boolean) => {
      const res = await api.patch<ApiResponse<Supplier>>(`/v1/suppliers/${id}/status`, { isActive });
      return res.data.data;
    },
  },

  // Vehicles
  vehicles: {
    getAll: async (params?: PaginationParams) => {
      const res = await api.get<ApiResponse<PagedResult<Vehicle>>>(`/v1/vehicles${toQueryString(params as Record<string, unknown>)}`);
      return res.data.data;
    },
    getById: async (id: string) => {
      const res = await api.get<ApiResponse<Vehicle>>(`/v1/vehicles/${id}`);
      return res.data.data;
    },
    create: async (data: {
      vehicleNumber: string;
      vehicleType?: string;
      description?: string;
    }) => {
      const res = await api.post<ApiResponse<Vehicle>>('/v1/vehicles', data);
      return res.data.data;
    },
    update: async (
      id: string,
      data: {
        vehicleNumber: string;
        vehicleType?: string;
        description?: string;
      }
    ) => {
      const res = await api.put<ApiResponse<Vehicle>>(`/v1/vehicles/${id}`, data);
      return res.data.data;
    },
    updateStatus: async (id: string, isActive: boolean) => {
      const res = await api.patch<ApiResponse<Vehicle>>(`/v1/vehicles/${id}/status`, { isActive });
      return res.data.data;
    },
  },

  // Drivers
  drivers: {
    getAll: async (params?: PaginationParams) => {
      const res = await api.get<ApiResponse<PagedResult<Driver>>>(`/v1/drivers${toQueryString(params as Record<string, unknown>)}`);
      return res.data.data;
    },
    getById: async (id: string) => {
      const res = await api.get<ApiResponse<Driver>>(`/v1/drivers/${id}`);
      return res.data.data;
    },
    create: async (data: {
      name: string;
      phone?: string;
      licenseNumber?: string;
    }) => {
      const res = await api.post<ApiResponse<Driver>>('/v1/drivers', data);
      return res.data.data;
    },
    update: async (
      id: string,
      data: {
        name: string;
        phone?: string;
        licenseNumber?: string;
      }
    ) => {
      const res = await api.put<ApiResponse<Driver>>(`/v1/drivers/${id}`, data);
      return res.data.data;
    },
    updateStatus: async (id: string, isActive: boolean) => {
      const res = await api.patch<ApiResponse<Driver>>(`/v1/drivers/${id}/status`, { isActive });
      return res.data.data;
    },
  },

  // Lookups
  lookups: {
    getCategories: async () => {
      const res = await api.get<ApiResponse<LookupItem[]>>('/v1/lookups/categories');
      return res.data.data;
    },
    getUnits: async () => {
      const res = await api.get<ApiResponse<LookupItem[]>>('/v1/lookups/units');
      return res.data.data;
    },
    getMaterials: async () => {
      const res = await api.get<ApiResponse<LookupItem[]>>('/v1/lookups/materials');
      return res.data.data;
    },
    getSuppliers: async () => {
      const res = await api.get<ApiResponse<LookupItem[]>>('/v1/lookups/suppliers');
      return res.data.data;
    },
    getVehicles: async () => {
      const res = await api.get<ApiResponse<LookupItem[]>>('/v1/lookups/vehicles');
      return res.data.data;
    },
    getDrivers: async () => {
      const res = await api.get<ApiResponse<LookupItem[]>>('/v1/lookups/drivers');
      return res.data.data;
    },
  },
};
