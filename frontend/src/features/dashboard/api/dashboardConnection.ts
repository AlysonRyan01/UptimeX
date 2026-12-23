import { HttpTransportType, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { getFreshAuthToken } from '../../../lib/http/client';

const baseUrl = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');

/** O que o dashboard usa de uma conexão com o hub (os testes fornecem uma falsa). */
export interface DashboardConnection {
  start(): Promise<void>;
  stop(): Promise<void>;
  on(event: 'dashboardChanged', handler: () => void): void;
  onclose(handler: () => void): void;
}

export function createDashboardConnection(): DashboardConnection {
  return (
    new HubConnectionBuilder()
      // Só WebSocket e sem negociação: dispensa afinidade de sessão entre instâncias.
      .withUrl(`${baseUrl}/hubs/dashboard`, {
        skipNegotiation: true,
        transport: HttpTransportType.WebSockets,
        accessTokenFactory: getFreshAuthToken
      })
      // Os logs do cliente incluiriam a URL com o access token.
      .configureLogging(LogLevel.None)
      .build()
  );
}
