import { buildQueryString, http } from '../../../lib/http/client';

export type DashboardPeriod = '24h' | '7d' | '30d';

export interface ActiveIncident {
  id: string;
  endpointId: string;
  endpointName: string;
  startedAtUtc: string;
  durationSeconds: number;
  failureReason: string | null;
  monitoringPaused: boolean;
}

export interface RecentCheck {
  id: string;
  endpointId: string;
  endpointName: string;
  startedAtUtc: string;
  isSuccess: boolean;
  statusCode: number | null;
  responseTimeMs: number | null;
  failureMessage: string | null;
  origin: 'Automatic' | 'Manual';
}

export interface Dashboard {
  generatedAtUtc: string;
  period: DashboardPeriod;
  from: string;
  to: string;
  endpoints: { total: number; online: number; offline: number; waiting: number; paused: number };
  availabilityPercent: number | null;
  averageResponseTimeMs: number | null;
  activeIncidentCount: number;
  activeIncidents: ActiveIncident[];
  recentChecks: RecentCheck[];
}

export const dashboardApi = {
  get: (period: DashboardPeriod, signal?: AbortSignal) =>
    http.get<Dashboard>(`/api/v1/dashboard${buildQueryString({ period })}`, signal)
};
