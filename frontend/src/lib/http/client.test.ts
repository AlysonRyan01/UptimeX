import { http as mswHttp, HttpResponse } from 'msw';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { server } from '../../test/server';
import { http, setAuthHandlers, setAuthToken } from './client';

const unauthorized = () =>
  HttpResponse.json(
    { status: 401, title: 'Não autenticado' },
    { status: 401, headers: { 'content-type': 'application/problem+json' } }
  );

describe('cliente HTTP autenticado', () => {
  afterEach(() => {
    setAuthHandlers(null);
    setAuthToken(null);
  });

  it('envia o token Bearer da memória', async () => {
    let authorization: string | null = null;
    server.use(
      mswHttp.get('*/api/v1/ping', ({ request }) => {
        authorization = request.headers.get('authorization');
        return HttpResponse.json({ ok: true });
      })
    );

    setAuthToken('token-1');
    await http.get('/api/v1/ping');

    expect(authorization).toBe('Bearer token-1');
  });

  it('compartilha uma única renovação entre requisições simultâneas e repete cada uma uma vez', async () => {
    let calls = 0;
    server.use(
      mswHttp.get('*/api/v1/ping', ({ request }) =>
        request.headers.get('authorization') === 'Bearer novo'
          ? HttpResponse.json({ ok: true })
          : unauthorized()
      )
    );
    const refresh = vi.fn(async () => {
      calls += 1;
      await new Promise((resolve) => setTimeout(resolve, 20));
      setAuthToken('novo');
      return true;
    });
    setAuthHandlers({ refresh, onUnauthorized: vi.fn() });
    setAuthToken('velho');

    const results = await Promise.all([
      http.get('/api/v1/ping'),
      http.get('/api/v1/ping'),
      http.get('/api/v1/ping')
    ]);

    expect(results).toEqual([{ ok: true }, { ok: true }, { ok: true }]);
    expect(calls).toBe(1);
  });

  it('não entra em laço: segundo 401 após renovar chama onUnauthorized e propaga o erro', async () => {
    let requests = 0;
    server.use(
      mswHttp.get('*/api/v1/ping', () => {
        requests += 1;
        return unauthorized();
      })
    );
    const onUnauthorized = vi.fn();
    setAuthHandlers({ refresh: async () => true, onUnauthorized });
    setAuthToken('token');

    await expect(http.get('/api/v1/ping')).rejects.toMatchObject({ status: 401 });

    expect(requests).toBe(2);
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });

  it('quando a renovação falha, chama onUnauthorized sem repetir a requisição', async () => {
    let requests = 0;
    server.use(
      mswHttp.get('*/api/v1/ping', () => {
        requests += 1;
        return unauthorized();
      })
    );
    const onUnauthorized = vi.fn();
    setAuthHandlers({
      refresh: async () => {
        throw new Error('refresh recusado');
      },
      onUnauthorized
    });

    await expect(http.get('/api/v1/ping')).rejects.toMatchObject({ status: 401 });

    expect(requests).toBe(1);
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });

  it('não tenta renovar em rotas /auth (credenciais inválidas seguem como erro comum)', async () => {
    server.use(mswHttp.post('*/api/v1/auth/login', unauthorized));
    const refresh = vi.fn(async () => true);
    setAuthHandlers({ refresh, onUnauthorized: vi.fn() });

    await expect(http.post('/api/v1/auth/login', {})).rejects.toMatchObject({ status: 401 });

    expect(refresh).not.toHaveBeenCalled();
  });
});
