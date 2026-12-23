import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query';
import { act, renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { hubs } from '../../../test/fakeHub';
import { dashboardKeys } from './useDashboard';
import { CONNECTED_POLL_MS, DISCONNECTED_POLL_MS, useDashboardLive } from './useDashboardLive';

/** Consulta lenta (3 s), para conferir que avisos seguidos não a cancelam. */
function setup() {
  const fetches = { started: 0, finished: 0, aborted: 0 };
  const client = new QueryClient();
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>{children}</QueryClientProvider>
  );
  const view = renderHook(
    () => {
      useQuery({
        queryKey: dashboardKeys.period('24h'),
        queryFn: ({ signal }) => {
          fetches.started += 1;
          signal.addEventListener('abort', () => (fetches.aborted += 1));
          return new Promise<number>((resolve) =>
            setTimeout(() => resolve(++fetches.finished), 3_000)
          );
        }
      });
      return useDashboardLive();
    },
    { wrapper }
  );
  return { fetches, ...view };
}

const advance = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms));

describe('useDashboardLive', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('consulta mais devagar quando conectado', async () => {
    const { result } = setup();
    await advance(0);

    expect(result.current.pollInterval).toBe(CONNECTED_POLL_MS);
    expect(result.current.isStale).toBe(false);
  });

  it('avisos durante uma consulta lenta não a cancelam e geram uma nova ao final', async () => {
    const { fetches } = setup();
    await advance(10_000);
    const before = fetches.finished;

    act(() => hubs[0].emitChanged());
    for (let i = 0; i < 6; i += 1) {
      await advance(1_000);
      act(() => hubs[0].emitChanged());
    }
    await advance(10_000);

    expect(fetches.aborted).toBe(0);
    expect(fetches.finished).toBeGreaterThanOrEqual(before + 2);
    expect(fetches.finished).toBe(fetches.started);
  });

  it('reconecta na hora sem mostrar o aviso (renovação do token)', async () => {
    const { result, fetches } = setup();
    await advance(10_000);
    const before = fetches.started;

    act(() => hubs[0].emitClose());
    await advance(100);

    expect(hubs[0].starts).toBe(2);
    expect(result.current.isStale).toBe(false);
    expect(fetches.started).toBeGreaterThan(before);
  });

  it('avisa quando fica sem conexão e volta ao normal em até 30 s após o retorno', async () => {
    const { result } = setup();
    await advance(100);

    hubs[0].failStart = true;
    act(() => hubs[0].emitClose());
    await advance(60_000);
    expect(result.current.isStale).toBe(true);
    expect(result.current.pollInterval).toBe(DISCONNECTED_POLL_MS);

    hubs[0].failStart = false;
    await advance(10_000);
    expect(result.current.isStale).toBe(false);
  });

  it('em DevAuth não abre o hub e fica na consulta periódica', async () => {
    vi.stubEnv('DEV', true);
    vi.stubEnv('VITE_DEV_AUTH', 'true');
    vi.resetModules();
    const fake = await import('../../../test/fakeHub');
    const { useDashboardLive: useInDevAuth } = await import('./useDashboardLive');
    const client = new QueryClient();

    const { result } = renderHook(() => useInDevAuth(), {
      wrapper: ({ children }: { children: ReactNode }) => (
        <QueryClientProvider client={client}>{children}</QueryClientProvider>
      )
    });

    expect(fake.hubs).toHaveLength(0);
    expect(result.current.pollInterval).toBe(DISCONNECTED_POLL_MS);
    expect(result.current.isStale).toBe(false);
    vi.unstubAllEnvs();
  });

  it('encerra a conexão ao desmontar e não tenta reconectar', async () => {
    const { unmount } = setup();
    await advance(100);

    unmount();
    act(() => hubs[0].emitClose());
    await advance(20_000);

    expect(hubs[0].stopped).toBe(true);
    expect(hubs[0].starts).toBe(1);
  });
});
