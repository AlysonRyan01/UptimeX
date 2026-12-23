import { http } from '../../../lib/http/client';

export const NOTIFICATION_KINDS = ['Open', 'Resolution'] as const;
export type NotificationKind = (typeof NOTIFICATION_KINDS)[number];

export const NOTIFICATION_STATUSES = ['Pending', 'Sent', 'Failed', 'NotSent'] as const;
export type NotificationStatus = (typeof NOTIFICATION_STATUSES)[number];

export interface NotificationPreferences {
  incidentAlertsEnabled: boolean;
  mutedEndpointIds: string[];
}

export interface NotificationDto {
  id: string;
  kind: NotificationKind;
  status: NotificationStatus;
  recipientName: string;
  createdAt: string;
  sentAt: string | null;
  attempts: number;
  failureReason: string | null;
}

export interface NotificationList {
  items: NotificationDto[];
}

export const notificationKeys = {
  all: ['notifications'] as const,
  preferences: () => [...notificationKeys.all, 'preferences'] as const,
  incident: (incidentId: string) => [...notificationKeys.all, 'incident', incidentId] as const
};

export function getNotificationPreferences(signal?: AbortSignal): Promise<NotificationPreferences> {
  return http.get<NotificationPreferences>('/api/v1/notifications/preferences', signal);
}

export function updateNotificationPreferences(
  incidentAlertsEnabled: boolean
): Promise<NotificationPreferences> {
  return http.put<NotificationPreferences>('/api/v1/notifications/preferences', {
    incidentAlertsEnabled
  });
}

export function muteEndpoint(endpointId: string): Promise<void> {
  return http.put<void>(`/api/v1/notifications/preferences/muted-endpoints/${endpointId}`, {});
}

export function unmuteEndpoint(endpointId: string): Promise<void> {
  return http.delete(`/api/v1/notifications/preferences/muted-endpoints/${endpointId}`);
}

export function listIncidentNotifications(
  incidentId: string,
  signal?: AbortSignal
): Promise<NotificationList> {
  return http.get<NotificationList>(`/api/v1/incidents/${incidentId}/notifications`, signal);
}
