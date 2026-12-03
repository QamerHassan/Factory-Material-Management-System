import api from './api';

export interface UserItem {
  id: string;
  username: string;
  email: string;
  fullName: string;
  phone?: string | null;
  isActive: boolean;
  roles: string[];
  permissions: string[];
}

export interface CreateUserData {
  username: string;
  email: string;
  password: string;
  fullName: string;
  role: string;
  phone?: string;
}

export const usersApi = {
  getUsers: async (params?: { search?: string; role?: string }): Promise<UserItem[]> => {
    const res = await api.get('/v1/users', { params });
    return res.data?.data || res.data || [];
  },

  createUser: async (data: CreateUserData): Promise<UserItem> => {
    const res = await api.post('/v1/users', data);
    return res.data?.data || res.data;
  },

  updateStatus: async (id: string, isActive: boolean): Promise<boolean> => {
    const res = await api.patch(`/v1/users/${id}/status`, { isActive });
    return res.data?.data ?? res.data;
  },

  updateRole: async (id: string, role: string): Promise<string[]> => {
    const res = await api.patch(`/v1/users/${id}/role`, { role });
    return res.data?.data ?? res.data;
  },

  resetPassword: async (id: string, newPassword: string): Promise<boolean> => {
    const res = await api.post(`/v1/users/${id}/reset-password`, { newPassword });
    return res.data?.data ?? res.data;
  },
};
