import { useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { createDashboardConnection } from '../api/dashboardConnection';
import { dashboardKeys } from './useDashboard';

export const CONNECTED_POLL_MS = 60_000;
export const DISCONNECTED_POLL_MS = 15_000;
/** Reconexões rápidas (renovação do token) não chegam a mostrar o aviso. */
export const STALE_AFTER_MS = 5_000;
const RETRY_DELAYS_MS = [0, 1_000, 2_000, 4_000, 8_000, 10_000];

const devAuthEnabled = import.meta.env.DEV && import.meta.env.VITE_DEV_AUTH === 'true';

/** Mantém o dashboard atualizado pelo hub e informa quando o tempo real está indisponível. */
export function useDashboardLive() {
  const queryClient = useQueryClient();
  const [isConnected, setConnected] = useState(false);
  const [isStale, setStale] = useState(false);

  useEffect(() => {
    // Em DevAuth não há token para o WebSocket: fica só a consulta periódica.
    if (devAuthEnabled) {
      return;
    }

    const connection = createDashboardConnection();
    let stopped = false;
    let attempt = 0;
    let retryTimer: ReturnType<typeof setTimeout> | undefined;
    let staleTimer: ReturnType<typeof setTimeout> | undefined;
    let refreshing = false;
    let pending = false;

    // Nunca cancela uma consulta em andamento (com avisos seguidos ela jamais terminaria):
    // espera terminar e consulta mais uma vez.
    async function refresh() {
      if (refreshing) {
        pending = true;
        return;
      }

      refreshing = true;
      do {
        pending = false;
        // Uma consulta que já estava em andamento pode ter lido dados anteriores ao aviso.
        if (queryClient.isFetching({ queryKey: dashboardKeys.all }) > 0) {
          pending = true;
        }

        await queryClient.invalidateQueries({ queryKey: dashboardKeys.all }, { cancelRefetch: false });
      } while (pending && !stopped);
      refreshing = false;
    }

    function markDisconnected() {
      setConnected(false);
      staleTimer ??= setTimeout(() => setStale(true), STALE_AFTER_MS);
    }

    function scheduleStart() {
      if (stopped) {
        return;
      }

      const delay = RETRY_DELAYS_MS[Math.min(attempt, RETRY_DELAYS_MS.length - 1)];
      attempt += 1;
      retryTimer = setTimeout(() => void start(), delay);
    }

    async function start() {
      try {
        await connection.start();
      } catch {
        scheduleStart();
        return;
      }

      if (stopped) {
        void connection.stop();
        return;
      }

      attempt = 0;
      clearTimeout(staleTimer);
      staleTimer = undefined;
      setConnected(true);
      setStale(false);
      // Recarrega tudo: eventos ocorridos durante a interrupção não são reenviados.
      void refresh();
    }

    connection.on('dashboardChanged', () => void refresh());
    connection.onclose(() => {
      if (!stopped) {
        markDisconnected();
        scheduleStart();
      }
    });
    markDisconnected();
    void start();

    return () => {
      stopped = true;
      clearTimeout(retryTimer);
      clearTimeout(staleTimer);
      void connection.stop();
    };
  }, [queryClient]);

  return { isStale, pollInterval: isConnected ? CONNECTED_POLL_MS : DISCONNECTED_POLL_MS };
}
