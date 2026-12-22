import { http } from '../../../lib/http/client';

export interface AuthOrganization {
  id: string;
  name: string;
}

export interface AuthUser {
  id: string;
  name: string;
  email: string;
  whatsAppNumber: string;
  organization: AuthOrganization;
}

export interface AuthResult {
  accessToken: string;
  expiresInSeconds: number;
  user: AuthUser;
}

export interface LoginInput {
  email: string;
  password: string;
}

export interface RegisterInput {
  name: string;
  email: string;
  whatsAppNumber: string;
  password: string;
  organizationName?: string;
}

export const authApi = {
  login: (input: LoginInput) => http.post<AuthResult>('/api/v1/auth/login', input),
  register: (input: RegisterInput) => http.post<AuthResult>('/api/v1/auth/register', input),
  refresh: () => http.post<AuthResult>('/api/v1/auth/refresh', {}),
  logout: () => http.post<void>('/api/v1/auth/logout', {}),
  me: () => http.get<AuthUser>('/api/v1/auth/me'),
  forgotPassword: (input: { email: string }) =>
    http.post<void>('/api/v1/auth/password/forgot', input),
  resetPassword: (input: { token: string; newPassword: string }) =>
    http.post<void>('/api/v1/auth/password/reset', input)
};
