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
}

export interface EndpointListParams {
  page: number;
  pageSize: number;
  search?: string;
  groupId?: string;
  ungrouped?: boolean;
  isActive?: boolean;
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
  detail: (id: string) => [...endpointKeys.all, 'detail', id] as const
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
    isActive: params.isActive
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
