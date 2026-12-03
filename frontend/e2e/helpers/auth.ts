import { Page } from '@playwright/test';

export interface MockUser {
  id: string;
  username: string;
  email: string;
  fullName: string;
  role: string;
  roles: string[];
  isActive: boolean;
  permissions: string[];
}

export const MOCK_USERS: Record<string, MockUser> = {
  admin: {
    id: '1',
    username: 'Admin',
    email: 'admin@factory.internal',
    fullName: 'System Admin',
    role: 'ADMIN',
    roles: ['ADMIN'],
    isActive: true,
    permissions: [],
  },
  employee: {
    id: '2',
    username: 'employee',
    email: 'employee@factory.internal',
    fullName: 'Test Employee',
    role: 'EMPLOYEE',
    roles: ['EMPLOYEE'],
    isActive: true,
    permissions: [],
  },
  checker: {
    id: '3',
    username: 'checker',
    email: 'checker@factory.internal',
    fullName: 'Test Checker',
    role: 'CHECKER',
    roles: ['CHECKER'],
    isActive: true,
    permissions: [],
  },
  manager: {
    id: '4',
    username: 'manager',
    email: 'manager@factory.internal',
    fullName: 'Test Manager',
    role: 'MANAGER',
    roles: ['MANAGER'],
    isActive: true,
    permissions: [],
  },
  gate: {
    id: '5',
    username: 'gate',
    email: 'gate@factory.internal',
    fullName: 'Gate Operator',
    role: 'GATE_OPERATOR',
    roles: ['GATE_OPERATOR'],
    isActive: true,
    permissions: [],
  },
};

/** Injects localStorage tokens so the app thinks we are logged in. */
export async function injectAuth(page: Page, role: keyof typeof MOCK_USERS) {
  const user = MOCK_USERS[role];
  await page.addInitScript(([u]) => {
    localStorage.setItem('accessToken', 'mock-jwt-token');
    localStorage.setItem('refreshToken', 'mock-refresh-token');
    localStorage.setItem('user', JSON.stringify(u));
  }, [user]);
}

/** Stubs /v1/auth/me to return the mocked user so the AuthProvider is happy. */
export async function stubAuthMe(page: Page, role: keyof typeof MOCK_USERS) {
  const user = MOCK_USERS[role];
  await page.route('**/api/v1/auth/me', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: user }),
    })
  );
}

/** Full login helper — injects localStorage AND stubs /me. */
export async function loginAs(page: Page, role: keyof typeof MOCK_USERS) {
  await injectAuth(page, role);
  await stubAuthMe(page, role);
}
