'use client';

import React, { createContext, useContext, useEffect, useState, useCallback } from 'react';
import { useRouter } from 'next/navigation';
import { User, LoginRequest, LoginResponse, ApiResponse } from '@/types/auth';
import { api } from '@/lib/api';

// ---- Normalise backend response -----------------------------------------
// Backend returns `roles: string[]`. Frontend uses `role: string` everywhere.
function normalizeUser(raw: any): User {
  const roles: string[] = Array.isArray(raw.roles) ? raw.roles : (raw.role ? [raw.role] : []);
  const primaryRole = (roles[0] ?? '').toUpperCase();
  return {
    id: String(raw.id),
    username: raw.username ?? '',
    email: raw.email ?? '',
    fullName: raw.fullName ?? '',
    phone: raw.phone ?? null,
    department: raw.department ?? null,
    isActive: raw.isActive ?? true,
    roles,
    role: primaryRole,
    permissions: Array.isArray(raw.permissions) ? raw.permissions : [],
  };
}

interface AuthContextType {
  user: User | null;
  token: string | null;
  isAuthenticated: boolean;
  isLoading: boolean;
  login: (credentials: LoginRequest) => Promise<LoginResponse>;
  logout: () => Promise<void>;
  hasRole: (roles: string | string[]) => boolean;
  hasPermission: (permission: string) => boolean;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<User | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const router = useRouter();

  // Load user and token on initial mount
  useEffect(() => {
    const initializeAuth = async () => {
      try {
        const storedToken = localStorage.getItem('accessToken');
        const storedUser = localStorage.getItem('user');

        if (storedToken && storedUser) {
          const parsed = normalizeUser(JSON.parse(storedUser));
          setToken(storedToken);
          setUser(parsed);

          // Silently verify/fetch latest user profile from API
          try {
            const res = await api.get<ApiResponse<any>>('/v1/auth/me');
            if (res.data.success && res.data.data) {
              const fresh = normalizeUser(res.data.data);
              setUser(fresh);
              localStorage.setItem('user', JSON.stringify(fresh));
            }
          } catch {
            // If token expired or network error, let the axios interceptor or subsequent requests handle it
          }
        }
      } catch (err) {
        console.error('Failed to initialize auth state', err);
      } finally {
        setIsLoading(false);
      }
    };

    initializeAuth();
  }, []);

  const login = useCallback(
    async (credentials: LoginRequest): Promise<LoginResponse> => {
      setIsLoading(true);
      try {
        const response = await api.post<ApiResponse<any>>('/v1/auth/login', credentials);
        if (response.data.success && response.data.data) {
          const authData = response.data.data;
          const normalizedUser = normalizeUser(authData.user);

          setToken(authData.accessToken);
          setUser(normalizedUser);

          localStorage.setItem('accessToken', authData.accessToken);
          localStorage.setItem('refreshToken', authData.refreshToken);
          localStorage.setItem('user', JSON.stringify(normalizedUser));

          // Return a normalized LoginResponse
          return {
            accessToken: authData.accessToken,
            refreshToken: authData.refreshToken,
            expiresIn: authData.expiresIn ?? 3600,
            user: normalizedUser,
          };
        } else {
          throw new Error(response.data.message || 'Login failed');
        }
      } finally {
        setIsLoading(false);
      }
    },
    []
  );

  const logout = useCallback(async () => {
    try {
      const refreshToken = localStorage.getItem('refreshToken');
      if (refreshToken) {
        await api.post('/v1/auth/logout', { refreshToken }).catch(() => {});
      }
    } finally {
      localStorage.removeItem('accessToken');
      localStorage.removeItem('refreshToken');
      localStorage.removeItem('user');
      setToken(null);
      setUser(null);
      router.push('/login');
    }
  }, [router]);

  const hasRole = useCallback(
    (roles: string | string[]): boolean => {
      if (!user) return false;
      const roleList = Array.isArray(roles) ? roles : [roles];
      return roleList.map((r) => r.toUpperCase()).includes(user.role.toUpperCase());
    },
    [user]
  );

  const hasPermission = useCallback(
    (permission: string): boolean => {
      if (!user || !user.permissions) return false;
      return user.permissions.includes(permission);
    },
    [user]
  );

  return (
    <AuthContext.Provider
      value={{
        user,
        token,
        isAuthenticated: !!token && !!user,
        isLoading,
        login,
        logout,
        hasRole,
        hasPermission,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export const useAuth = () => {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
};
