import { http, HttpResponse } from 'msw';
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
  updatedAt: '2026-12-22T10:00:00Z'
};

export const sampleGroup: GroupDto = {
  id: '22222222-2222-4222-8222-222222222222',
  name: 'Produção',
  description: 'Ambiente de produção',
  endpointCount: 1,
  createdAt: '2026-12-22T09:00:00Z',
  updatedAt: '2026-12-22T09:00:00Z'
};

export const handlers = [
  http.get('*/api/v1/groups', () =>
    HttpResponse.json({
      items: [sampleGroup],
      page: 1,
      pageSize: 100,
      totalItems: 1,
      totalPages: 1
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
