import { buildQueryString, http, type PagedResult } from '../../../lib/http/client';

export interface GroupDto {
  id: string;
  name: string;
  description: string | null;
  endpointCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface GroupListParams {
  page: number;
  pageSize: number;
}

export interface CreateGroupInput {
  name: string;
  description: string | null;
}

export interface UpdateGroupInput {
  name: string;
  description: string | null;
}

const basePath = '/api/v1/groups';

export const groupKeys = {
  all: ['groups'] as const,
  list: (params: GroupListParams) => [...groupKeys.all, 'list', params] as const
};

export function listGroups(
  params: GroupListParams,
  signal?: AbortSignal
): Promise<PagedResult<GroupDto>> {
  const query = buildQueryString({ page: params.page, pageSize: params.pageSize });
  return http.get<PagedResult<GroupDto>>(`${basePath}${query}`, signal);
}

export function createGroup(input: CreateGroupInput): Promise<GroupDto> {
  return http.post<GroupDto>(basePath, input);
}

export function updateGroup(id: string, input: UpdateGroupInput): Promise<GroupDto> {
  return http.put<GroupDto>(`${basePath}/${id}`, input);
}

export function deleteGroup(id: string): Promise<void> {
  return http.delete(`${basePath}/${id}`);
}
