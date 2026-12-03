export interface User {
  id: string;          // UUID from backend
  username: string;
  email: string;
  fullName: string;
  phone?: string | null;
  department?: string | null;
  // Backend returns roles[] array; we normalise to a single `role` string in AuthContext
  roles: string[];
  role: string;        // primary role (roles[0].toUpperCase())
  isActive: boolean;
  permissions: string[];
}

export interface LoginRequest {
  usernameOrEmail: string;
  password: string;
}

export interface LoginResponse {
  accessToken: string;
  refreshToken: string;
  expiresIn: number;   // seconds – what the backend actually sends
  user: User;
}

export interface RefreshTokenRequest {
  refreshToken: string;
}

export interface ApiResponse<T> {
  success: boolean;
  message: string;
  data: T;
  errors: string[];
}

export type UserRole = 'ADMIN' | 'EMPLOYEE' | 'CHECKER' | 'MANAGER' | 'GATE_OPERATOR';
