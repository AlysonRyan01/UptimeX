import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { MONITORING_REFRESH_MS } from '../../endpoints/hooks/useEndpoints';
import {
  availabilityKeys,
  getEndpointAvailability,
  getOrganizationAvailability,
  incidentKeys,
  listEndpointIncidents,
  listIncidents,
  resolveIncident,
  updateIncidentDescription,
  type AvailabilityParams,
  type IncidentListParams
} from '../api/incidentsApi';

export function useIncidents(params: IncidentListParams) {
  return useQuery({
    queryKey: incidentKeys.list(params),
    queryFn: ({ signal }) => listIncidents(params, signal),
    placeholderData: keepPreviousData,
    refetchInterval: MONITORING_REFRESH_MS,
    refetchIntervalInBackground: false
  });
}

export function useEndpointIncidents(endpointId: string, params: IncidentListParams) {
  return useQuery({
    queryKey: incidentKeys.endpointList(endpointId, params),
    queryFn: ({ signal }) => listEndpointIncidents(endpointId, params, signal),
    placeholderData: keepPreviousData,
    refetchInterval: MONITORING_REFRESH_MS,
    refetchIntervalInBackground: false
  });
}

export function useResolveIncident() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, description }: { id: string; description: string }) =>
      resolveIncident(id, description),
    onSettled: () => queryClient.invalidateQueries({ queryKey: incidentKeys.all })
  });
}

export function useUpdateIncidentDescription() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ id, description }: { id: string; description: string }) =>
      updateIncidentDescription(id, description),
    onSettled: () => queryClient.invalidateQueries({ queryKey: incidentKeys.all })
  });
}

export function useAvailability(endpointId: string | undefined, params: AvailabilityParams) {
  return useQuery({
    queryKey: endpointId
      ? availabilityKeys.endpoint(endpointId, params)
      : availabilityKeys.organization(params),
    queryFn: ({ signal }) =>
      endpointId
        ? getEndpointAvailability(endpointId, params, signal)
        : getOrganizationAvailability(params, signal),
    placeholderData: keepPreviousData,
    refetchInterval: MONITORING_REFRESH_MS,
    refetchIntervalInBackground: false
  });
}
