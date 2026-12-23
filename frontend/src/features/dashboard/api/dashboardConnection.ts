import { HttpTransportType, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { getFreshAuthToken } from '../../../lib/http/client';

const baseUrl = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');

export interface DashboardConnection {
  start(): Promise<void>;
  stop(): Promise<void>;
  on(event: 'dashboardChanged', handler: () => void): void;
  onclose(handler: () => void): void;
}

export function createDashboardConnection(): DashboardConnection {
  return (
    new HubConnectionBuilder()
      .withUrl(`${baseUrl}/hubs/dashboard`, {
        skipNegotiation: true,
        transport: HttpTransportType.WebSockets,
        accessTokenFactory: getFreshAuthToken
      })
      .configureLogging(LogLevel.None)
      .build()
  );
}
