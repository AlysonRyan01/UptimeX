import { buildQueryString, http } from '../../../lib/http/client';

export const INCIDENT_STATUSES = [
  'Open',
  'ResolvedAutomatically',
  'ResolvedManually',
  'ClosedByReactivation',
  'ClosedByDeletion'
] as const;

export type IncidentStatus = (typeof INCIDENT_STATUSES)[number];

export interface ResolvedByDto {
  id: string;
  name: string;
}

export interface IncidentDto {
  id: string;
  endpointId: string;
  endpointName: string;
  status: IncidentStatus;
  startedAt: string;
  endedAt: string | null;
  durationSeconds: number;
  isOngoing: boolean;
  monitoringPaused: boolean;
  failureMessage: string | null;
  description: string | null;
  resolvedBy: ResolvedByDto | null;
}

export interface IncidentPageDto {
  items: IncidentDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface AvailabilityDto {
  from: string;
  to: string;
  availabilityPercent: number | null;
  incidentCount: number;
  downtimeSeconds: number;
  monitoredSeconds: number;
  endpointsConsidered?: number;
}

export type IncidentStatusFilter = 'open' | 'closed';

export interface IncidentListParams {
  page?: number;
  pageSize?: number;
  status?: IncidentStatusFilter;
  endpointId?: string;
  from?: string;
  to?: string;
}

export const incidentKeys = {
  all: ['incidents'] as const,
  lists: () => [...incidentKeys.all, 'list'] as const,
  list: (params: IncidentListParams) => [...incidentKeys.lists(), params] as const,
  endpointLists: (endpointId: string) => [...incidentKeys.all, 'endpoint', endpointId] as const,
  endpointList: (endpointId: string, params: IncidentListParams) =>
    [...incidentKeys.endpointLists(endpointId), params] as const
};

function toQuery(params: IncidentListParams): string {
  return buildQueryString({
    page: params.page,
    pageSize: params.pageSize,
    status: params.status,
    endpointId: params.endpointId,
    from: params.from,
    to: params.to
  });
}

export function listIncidents(params: IncidentListParams, signal?: AbortSignal): Promise<IncidentPageDto> {
  return http.get<IncidentPageDto>(`/api/v1/incidents${toQuery(params)}`, signal);
}

export function listEndpointIncidents(
  endpointId: string,
  params: IncidentListParams,
  signal?: AbortSignal
): Promise<IncidentPageDto> {
  return http.get<IncidentPageDto>(
    `/api/v1/endpoints/${endpointId}/incidents${toQuery({ ...params, endpointId: undefined })}`,
    signal
  );
}

export function resolveIncident(id: string, description: string): Promise<IncidentDto> {
  return http.post<IncidentDto>(`/api/v1/incidents/${id}/resolution`, { description });
}

export function updateIncidentDescription(id: string, description: string): Promise<IncidentDto> {
  return http.put<IncidentDto>(`/api/v1/incidents/${id}/description`, { description });
}

export interface AvailabilityParams {
  from?: string;
  to?: string;
}

export const availabilityKeys = {
  all: ['availability'] as const,
  organization: (params: AvailabilityParams) => [...availabilityKeys.all, 'organization', params] as const,
  endpoint: (endpointId: string, params: AvailabilityParams) =>
    [...availabilityKeys.all, 'endpoint', endpointId, params] as const
};

export function getOrganizationAvailability(
  params: AvailabilityParams,
  signal?: AbortSignal
): Promise<AvailabilityDto> {
  return http.get<AvailabilityDto>(
    `/api/v1/incidents/availability${buildQueryString({ from: params.from, to: params.to })}`,
    signal
  );
}

export function getEndpointAvailability(
  endpointId: string,
  params: AvailabilityParams,
  signal?: AbortSignal
): Promise<AvailabilityDto> {
  return http.get<AvailabilityDto>(
    `/api/v1/endpoints/${endpointId}/availability${buildQueryString({ from: params.from, to: params.to })}`,
    signal
  );
}
