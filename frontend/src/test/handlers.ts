import { http, HttpResponse } from 'msw';
import type { AuthResult, AuthUser } from '../features/auth/api/authApi';
import type { EndpointDto } from '../features/endpoints/api/endpointsApi';
import type { GroupDto } from '../features/groups/api/groupsApi';

export const sampleEndpoint: EndpointDto = {
  id: '11111111-1111-4111-8111-111111111111',
  name: 'Health Check da API',
  url: 'https://api.exemplo.com/health',
  method: 'GET',
  intervalSeconds: 300,
  timeoutSeconds: 30,
  expectedStatusCodes: [200],
  isActive: true,
  group: { id: '22222222-2222-4222-8222-222222222222', name: 'Produção' },
  createdAt: '2026-12-22T10:00:00Z',
  updatedAt: '2026-12-22T10:00:00Z',
  health: {
    state: 'Online',
    consecutiveFailures: 0,
    lastCheckAt: '2026-12-22T10:05:00Z',
    lastCheckSucceeded: true,
    lastStatusCode: 200,
    lastResponseTimeMs: 120,
    lastFailureMessage: null,
    lastStateChangedAt: '2026-12-22T10:05:00Z'
  }
};

export const sampleGroup: GroupDto = {
  id: '22222222-2222-4222-8222-222222222222',
  name: 'Produção',
  description: 'Ambiente de produção',
  endpointCount: 1,
  createdAt: '2026-12-22T09:00:00Z',
  updatedAt: '2026-12-22T09:00:00Z'
};

export const sampleUser: AuthUser = {
  id: '33333333-3333-4333-8333-333333333333',
  name: 'Maria Silva',
  email: 'maria@exemplo.com',
  whatsAppNumber: '5511912345678',
  organization: { id: '44444444-4444-4444-8444-444444444444', name: 'Acme' }
};

export const sampleAuthResult: AuthResult = {
  accessToken: 'access-token-de-teste',
  expiresInSeconds: 900,
  user: sampleUser
};

export const authHandlers = [
  http.post('*/api/v1/auth/login', () => HttpResponse.json(sampleAuthResult)),
  http.post('*/api/v1/auth/register', () => HttpResponse.json(sampleAuthResult, { status: 201 })),
  http.post('*/api/v1/auth/refresh', () =>
    HttpResponse.json(
      { status: 401, title: 'Não autenticado', code: 'invalid_refresh_token' },
      { status: 401, headers: { 'content-type': 'application/problem+json' } }
    )
  ),
  http.post('*/api/v1/auth/logout', () => new HttpResponse(null, { status: 204 })),
  http.get('*/api/v1/auth/me', () => HttpResponse.json(sampleUser)),
  http.post('*/api/v1/auth/password/forgot', () => new HttpResponse(null, { status: 202 })),
  http.post('*/api/v1/auth/password/reset', () => new HttpResponse(null, { status: 204 }))
];

export const handlers = [
  ...authHandlers,
  http.get('*/api/v1/groups', () =>
    HttpResponse.json({
      items: [sampleGroup],
      page: 1,
      pageSize: 100,
      totalItems: 1,
      totalPages: 1
    })
  ),
  http.get('*/api/v1/endpoints/:id/checks', () =>
    HttpResponse.json({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      summary: { total: 0, successes: 0, failures: 0, successRate: null, averageResponseTimeMs: null }
    })
  ),
  http.get('*/api/v1/endpoints', () =>
    HttpResponse.json({
      items: [sampleEndpoint],
      page: 1,
      pageSize: 20,
      totalItems: 1,
      totalPages: 1
    })
  )
];
