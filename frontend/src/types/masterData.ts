export interface Category {
  id: string;
  name: string;
  description?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface Unit {
  id: string;
  name: string;
  abbreviation: string;
  createdAt: string;
}

export interface Material {
  id: string;
  materialCode: string;
  name: string;
  description?: string | null;
  categoryId: string;
  categoryName: string;
  unitId: string;
  unitName: string;
  unitAbbreviation: string;
  minimumStock: number;
  maximumStock?: number | null;
  currentStock: number;
  isLowStock: boolean;
  isActive: boolean;
  materialType?: string;
  isPerishable?: boolean;
  shelfLifeDays?: number | null;
  storageType?: string;
  createdAt: string;
  updatedAt: string;
}

export interface Supplier {
  id: string;
  name: string;
  contactPerson?: string | null;
  phone?: string | null;
  email?: string | null;
  address?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface Vehicle {
  id: string;
  vehicleNumber: string;
  vehicleType?: string | null;
  description?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface Driver {
  id: string;
  name: string;
  phone?: string | null;
  licenseNumber?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface LookupItem {
  id: string;
  name: string;
  code?: string | null;
  extra?: string | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PaginationParams {
  page?: number;
  pageSize?: number;
  search?: string;
  sortBy?: string;
  sortDescending?: boolean;
  isActive?: boolean;
}

export interface MaterialFilterParams extends PaginationParams {
  categoryId?: string;
  lowStock?: boolean;
}
