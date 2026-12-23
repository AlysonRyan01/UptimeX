import { http, HttpResponse } from 'msw';
import type { Dashboard } from '../features/dashboard/api/dashboardApi';
import type { AuthResult, AuthUser } from '../features/auth/api/authApi';
import type { EndpointDto } from '../features/endpoints/api/endpointsApi';
import type { IncidentDto } from '../features/incidents/api/incidentsApi';
import type {
  NotificationList,
  NotificationPreferences
} from '../features/notifications/api/notificationsApi';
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

export const sampleOpenIncident: IncidentDto = {
  id: '55555555-5555-4555-8555-555555555555',
  endpointId: '11111111-1111-4111-8111-111111111111',
  endpointName: 'Health Check da API',
  status: 'Open',
  startedAt: '2026-12-22T10:00:00Z',
  endedAt: null,
  durationSeconds: 3725,
  isOngoing: true,
  monitoringPaused: false,
  failureMessage: 'o destino não respondeu dentro do tempo limite',
  description: null,
  resolvedBy: null
};

export const sampleClosedIncident: IncidentDto = {
  id: '66666666-6666-4666-8666-666666666666',
  endpointId: '11111111-1111-4111-8111-111111111111',
  endpointName: 'Health Check da API',
  status: 'ResolvedAutomatically',
  startedAt: '2026-12-21T08:00:00Z',
  endedAt: '2026-12-21T08:30:00Z',
  durationSeconds: 1800,
  isOngoing: false,
  monitoringPaused: false,
  failureMessage: 'o destino respondeu com o código 500',
  description: 'Causa: deploy com erro',
  resolvedBy: null
};

export const sampleAvailability = {
  from: '2026-12-21T12:00:00Z',
  to: '2026-12-22T12:00:00Z',
  availabilityPercent: 99.5,
  incidentCount: 1,
  downtimeSeconds: 432,
  monitoredSeconds: 86400
};

export const samplePreferences: NotificationPreferences = {
  incidentAlertsEnabled: true,
  mutedEndpointIds: []
};

export const sampleNotificationList: NotificationList = {
  items: [
    {
      id: '33333333-3333-4333-8333-333333333333',
      kind: 'Open',
      status: 'Sent',
      recipientName: 'Ana Souza',
      createdAt: '2026-12-22T10:06:00Z',
      sentAt: '2026-12-22T10:06:05Z',
      attempts: 1,
      failureReason: null
    },
    {
      id: '44444444-4444-4444-8444-444444444444',
      kind: 'Open',
      status: 'Failed',
      recipientName: 'Bruno Lima',
      createdAt: '2026-12-22T10:06:00Z',
      sentAt: null,
      attempts: 2,
      failureReason: 'retry_window_expired'
    }
  ]
};

export function incidentPage(items: IncidentDto[], page = 1, pageSize = 20, totalCount = items.length) {
  return { items, page, pageSize, totalCount };
}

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

export const sampleDashboard: Dashboard = {
  generatedAtUtc: '2026-12-23T12:00:00Z',
  period: '24h',
  from: '2026-12-22T12:00:00Z',
  to: '2026-12-23T12:00:00Z',
  endpoints: { total: 5, online: 2, offline: 1, waiting: 1, paused: 1 },
  availabilityPercent: 99.5,
  averageResponseTimeMs: 120.6,
  activeIncidentCount: 1,
  activeIncidents: [
    {
      id: '55555555-5555-4555-8555-555555555555',
      endpointId: '99999999-9999-4999-8999-999999999999',
      endpointName: 'API de pagamentos',
      startedAtUtc: '2026-12-23T11:00:00Z',
      durationSeconds: 3600,
      failureReason: 'O destino não respondeu dentro do tempo limite.',
      monitoringPaused: true
    }
  ],
  recentChecks: [
    {
      id: '66666666-6666-4666-8666-666666666666',
      endpointId: '11111111-1111-4111-8111-111111111111',
      endpointName: 'Health Check da API',
      startedAtUtc: '2026-12-23T11:59:00Z',
      isSuccess: true,
      statusCode: 200,
      responseTimeMs: 120,
      failureMessage: null,
      origin: 'Automatic'
    }
  ]
};

export const handlers = [
  ...authHandlers,
  http.get('*/api/v1/dashboard', () => HttpResponse.json(sampleDashboard)),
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
  http.get('*/api/v1/endpoints/:id/availability', () => HttpResponse.json(sampleAvailability)),
  http.get('*/api/v1/notifications/preferences', () => HttpResponse.json(samplePreferences)),
  http.put('*/api/v1/notifications/preferences', () => HttpResponse.json(samplePreferences)),
  http.put(
    '*/api/v1/notifications/preferences/muted-endpoints/:id',
    () => new HttpResponse(null, { status: 204 })
  ),
  http.delete(
    '*/api/v1/notifications/preferences/muted-endpoints/:id',
    () => new HttpResponse(null, { status: 204 })
  ),
  http.get('*/api/v1/incidents/:id/notifications', () => HttpResponse.json(sampleNotificationList)),
  http.get('*/api/v1/incidents/availability', () => HttpResponse.json(sampleAvailability)),
  http.get('*/api/v1/endpoints/:id/incidents', () => HttpResponse.json(incidentPage([]))),
  http.get('*/api/v1/incidents', () =>
    HttpResponse.json(incidentPage([sampleOpenIncident, sampleClosedIncident]))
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
