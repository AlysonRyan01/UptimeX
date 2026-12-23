import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { MONITORING_REFRESH_MS } from '../../endpoints/hooks/useEndpoints';
import {
  getNotificationPreferences,
  listIncidentNotifications,
  muteEndpoint,
  notificationKeys,
  unmuteEndpoint,
  updateNotificationPreferences
} from '../api/notificationsApi';

export function useNotificationPreferences() {
  return useQuery({
    queryKey: notificationKeys.preferences(),
    queryFn: ({ signal }) => getNotificationPreferences(signal)
  });
}

export function useUpdatePreferences() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (incidentAlertsEnabled: boolean) => updateNotificationPreferences(incidentAlertsEnabled),
    onSettled: () => queryClient.invalidateQueries({ queryKey: notificationKeys.preferences() })
  });
}

export function useSetEndpointMuted() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ endpointId, muted }: { endpointId: string; muted: boolean }) =>
      muted ? muteEndpoint(endpointId) : unmuteEndpoint(endpointId),
    onSettled: () => queryClient.invalidateQueries({ queryKey: notificationKeys.preferences() })
  });
}

export function useIncidentNotifications(incidentId: string, enabled: boolean) {
  return useQuery({
    queryKey: notificationKeys.incident(incidentId),
    queryFn: ({ signal }) => listIncidentNotifications(incidentId, signal),
    enabled,
    refetchInterval: MONITORING_REFRESH_MS,
    refetchIntervalInBackground: false
  });
}
