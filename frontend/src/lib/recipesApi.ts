import { api } from './api';
import { ApiResponse } from '@/types/auth';
import { PagedResult } from '@/types/masterData';
import {
  RecipeDto,
  CreateRecipeDto,
  UpdateRecipeDto,
  RecipeFilterParams,
  RecipeScalingResultDto,
} from '@/types/recipes';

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

export const recipesApi = {
  getAll: async (params?: RecipeFilterParams) => {
    const res = await api.get<ApiResponse<PagedResult<RecipeDto>>>(
      `/v1/recipes${toQueryString(params as Record<string, unknown>)}`
    );
    return res.data.data;
  },

  getById: async (id: string) => {
    const res = await api.get<ApiResponse<RecipeDto>>(`/v1/recipes/${id}`);
    return res.data.data;
  },

  getActiveByProduct: async (productId: string) => {
    const res = await api.get<ApiResponse<RecipeDto>>(`/v1/recipes/product/${productId}/active`);
    return res.data.data;
  },

  calculateRequirements: async (id: string, outputQuantity: number) => {
    const res = await api.get<ApiResponse<RecipeScalingResultDto>>(
      `/v1/recipes/${id}/requirements?outputQuantity=${outputQuantity}`
    );
    return res.data.data;
  },

  create: async (dto: CreateRecipeDto) => {
    const res = await api.post<ApiResponse<RecipeDto>>('/v1/recipes', dto);
    return res.data.data;
  },

  update: async (id: string, dto: UpdateRecipeDto) => {
    const res = await api.put<ApiResponse<RecipeDto>>(`/v1/recipes/${id}`, dto);
    return res.data.data;
  },

  activate: async (id: string) => {
    const res = await api.post<ApiResponse<RecipeDto>>(`/v1/recipes/${id}/activate`);
    return res.data.data;
  },

  retire: async (id: string) => {
    const res = await api.post<ApiResponse<RecipeDto>>(`/v1/recipes/${id}/retire`);
    return res.data.data;
  },
};
