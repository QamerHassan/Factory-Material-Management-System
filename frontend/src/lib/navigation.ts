export interface NavItem {
  title: string;
  href: string;
  icon: string;
  badge?: string;
  roles: string[];
}

export const ROLE_HOME_ROUTES: Record<string, string> = {
  ADMIN: '/admin',
  EMPLOYEE: '/employee',
  CHECKER: '/checker',
  MANAGER: '/manager',
  GATE_OPERATOR: '/gate',
  GATE: '/gate', // legacy alias
  PRODUCTION: '/production/recipes',
};

export const getHomeRouteForRole = (role?: string): string => {
  if (!role) return '/login';
  return ROLE_HOME_ROUTES[role.toUpperCase()] || '/dashboard';
};
