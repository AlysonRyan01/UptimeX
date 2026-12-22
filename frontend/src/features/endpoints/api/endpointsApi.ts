import { buildQueryString, http, type PagedResult } from '../../../lib/http/client';

export const HTTP_METHODS = [
  'GET',
  'POST',
  'PUT',
  'PATCH',
  'DELETE',
  'HEAD',
  'OPTIONS'
] as const;

export type EndpointHttpMethod = (typeof HTTP_METHODS)[number];

export interface EndpointGroupSummary {
  id: string;
  name: string;
}

export const HEALTH_STATES = ['Waiting', 'Online', 'Offline', 'Paused'] as const;

export type EndpointHealthState = (typeof HEALTH_STATES)[number];

export interface EndpointHealthDto {
  state: EndpointHealthState;
  consecutiveFailures: number;
  lastCheckAt: string | null;
  lastCheckSucceeded: boolean | null;
  lastStatusCode: number | null;
  lastResponseTimeMs: number | null;
  lastFailureMessage: string | null;
  lastStateChangedAt: string | null;
}

export interface EndpointDto {
  id: string;
  name: string;
  url: string;
  method: EndpointHttpMethod;
  intervalSeconds: number;
  timeoutSeconds: number;
  expectedStatusCodes: number[];
  isActive: boolean;
  group: EndpointGroupSummary | null;
  createdAt: string;
  updatedAt: string;
  health: EndpointHealthDto;
}

export interface EndpointListParams {
  page: number;
  pageSize: number;
  search?: string;
  groupId?: string;
  ungrouped?: boolean;
  isActive?: boolean;
  state?: EndpointHealthState;
}

export interface CreateEndpointInput {
  name: string;
  url: string;
  method: EndpointHttpMethod;
  intervalSeconds: number;
  timeoutSeconds: number;
  expectedStatusCodes: number[];
  isActive: boolean;
  groupId: string | null;
}

export interface UpdateEndpointInput {
  name: string;
  url: string;
  method: EndpointHttpMethod;
  intervalSeconds: number;
  timeoutSeconds: number;
  expectedStatusCodes: number[];
  groupId: string | null;
}

const basePath = '/api/v1/endpoints';

export const endpointKeys = {
  all: ['endpoints'] as const,
  lists: () => [...endpointKeys.all, 'list'] as const,
  list: (params: EndpointListParams) => [...endpointKeys.lists(), params] as const,
  detail: (id: string) => [...endpointKeys.all, 'detail', id] as const,
  checks: (id: string) => [...endpointKeys.all, 'checks', id] as const,
  checkList: (id: string, params: CheckListParams) =>
    [...endpointKeys.checks(id), params] as const
};

export function listEndpoints(
  params: EndpointListParams,
  signal?: AbortSignal
): Promise<PagedResult<EndpointDto>> {
  const query = buildQueryString({
    page: params.page,
    pageSize: params.pageSize,
    search: params.search?.trim(),
    groupId: params.groupId,
    ungrouped: params.ungrouped ? true : undefined,
    isActive: params.isActive,
    state: params.state
  });

  return http.get<PagedResult<EndpointDto>>(`${basePath}${query}`, signal);
}

export function getEndpoint(id: string, signal?: AbortSignal): Promise<EndpointDto> {
  return http.get<EndpointDto>(`${basePath}/${id}`, signal);
}

export function createEndpoint(input: CreateEndpointInput): Promise<EndpointDto> {
  return http.post<EndpointDto>(basePath, input);
}

export function updateEndpoint(id: string, input: UpdateEndpointInput): Promise<EndpointDto> {
  return http.put<EndpointDto>(`${basePath}/${id}`, input);
}

export function setEndpointStatus(id: string, isActive: boolean): Promise<EndpointDto> {
  return http.patch<EndpointDto>(`${basePath}/${id}/status`, { isActive });
}

export function deleteEndpoint(id: string): Promise<void> {
  return http.delete(`${basePath}/${id}`);
}

export type CheckOrigin = 'Automatic' | 'Manual';

export type CheckFailureCategory =
  | 'UnexpectedStatusCode'
  | 'Timeout'
  | 'ConnectionFailed'
  | 'DnsFailure'
  | 'TlsFailure'
  | 'BlockedDestination'
  | 'InternalError';

export interface CheckResultDto {
  id: string;
  origin: CheckOrigin;
  startedAt: string;
  durationMs: number;
  isSuccess: boolean;
  statusCode: number | null;
  responseTimeMs: number | null;
  failureCategory: CheckFailureCategory | null;
  failureMessage: string | null;
}

export interface CheckSummaryDto {
  total: number;
  successes: number;
  failures: number;
  successRate: number | null;
  averageResponseTimeMs: number | null;
}

export interface CheckHistoryDto {
  items: CheckResultDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  summary: CheckSummaryDto;
}

export interface CheckListParams {
  page: number;
  pageSize: number;
  from?: string;
  to?: string;
  result?: 'success' | 'failure';
  statusCode?: number;
}

export function listChecks(
  id: string,
  params: CheckListParams,
  signal?: AbortSignal
): Promise<CheckHistoryDto> {
  const query = buildQueryString({
    page: params.page,
    pageSize: params.pageSize,
    from: params.from,
    to: params.to,
    result: params.result,
    statusCode: params.statusCode
  });

  return http.get<CheckHistoryDto>(`${basePath}/${id}/checks${query}`, signal);
}

export function runCheck(id: string): Promise<void> {
  return http.post<void>(`${basePath}/${id}/checks`, undefined);
}
