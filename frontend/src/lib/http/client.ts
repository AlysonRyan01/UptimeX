import { ApiError, parseProblemDetails } from './problemDetails';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

type QueryValue = string | number | boolean | null | undefined;

const baseUrl = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');

let authToken: string | null = import.meta.env.VITE_AUTH_TOKEN ?? null;

export function setAuthToken(token: string | null): void {
  authToken = token;
}

function expiresWithin(token: string, seconds: number): boolean {
  try {
    const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const { exp } = JSON.parse(atob(payload)) as { exp?: number };
    return typeof exp === 'number' && exp * 1000 - Date.now() < seconds * 1000;
  } catch {
    return false;
  }
}

/** Access token para conexões fora do `fetch` (hub em tempo real), renovado antes se estiver vencendo. */
export async function getFreshAuthToken(): Promise<string> {
  if (authToken && expiresWithin(authToken, 30)) {
    await refreshOnce();
  }

  return authToken ?? '';
}

interface AuthHandlers {
  /** Tenta renovar a sessão; resolve `true` quando um novo access token já foi aplicado. */
  refresh: () => Promise<boolean>;
  /** Chamado quando a sessão não pôde ser renovada. */
  onUnauthorized: () => void;
}

let authHandlers: AuthHandlers | null = null;
let refreshInFlight: Promise<boolean> | null = null;

export function setAuthHandlers(handlers: AuthHandlers | null): void {
  authHandlers = handlers;
  refreshInFlight = null;
}

const AUTH_PATH_PREFIX = '/api/v1/auth/';

/** Uma única renovação em andamento, compartilhada por todas as requisições que receberam 401. */
function refreshOnce(): Promise<boolean> {
  if (!authHandlers) {
    return Promise.resolve(false);
  }

  refreshInFlight ??= authHandlers
    .refresh()
    .catch(() => false)
    .finally(() => {
      refreshInFlight = null;
    });
  return refreshInFlight;
}

export function buildQueryString(params: Record<string, QueryValue>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === null || value === undefined || value === '') {
      continue;
    }

    search.set(key, String(value));
  }

  const query = search.toString();
  return query.length > 0 ? `?${query}` : '';
}

function buildHeaders(hasBody: boolean): Headers {
  const headers = new Headers({ Accept: 'application/json' });

  if (hasBody) {
    headers.set('Content-Type', 'application/json');
  }

  if (import.meta.env.DEV && import.meta.env.VITE_DEV_AUTH === 'true') {
    const tenantId = import.meta.env.VITE_DEV_TENANT_ID;
    const userId = import.meta.env.VITE_DEV_USER_ID;
    if (tenantId) {
      headers.set('X-Dev-Tenant-Id', tenantId);
    }

    if (userId) {
      headers.set('X-Dev-User-Id', userId);
    }
  } else if (authToken) {
    headers.set('Authorization', `Bearer ${authToken}`);
  }

  return headers;
}

async function parseResponse<T>(response: Response): Promise<T> {
  if (response.status === 204) {
    return undefined as T;
  }

  const contentType = response.headers.get('content-type') ?? '';
  const hasJson = contentType.includes('json');
  const payload: unknown = hasJson
    ? await response.json().catch(() => undefined)
    : await response.text().catch(() => undefined);

  if (!response.ok) {
    throw new ApiError(response.status, parseProblemDetails(payload, response.status));
  }

  return payload as T;
}

async function send(
  method: string,
  path: string,
  body: unknown,
  signal?: AbortSignal
): Promise<Response> {
  const hasBody = body !== undefined;
  try {
    return await fetch(`${baseUrl}${path}`, {
      method,
      headers: buildHeaders(hasBody),
      body: hasBody ? JSON.stringify(body) : undefined,
      signal
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error;
    }

    throw new ApiError(0, {
      status: 0,
      title: 'Falha de conexão',
      detail: 'Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.'
    });
  }
}

async function request<T>(
  method: string,
  path: string,
  body?: unknown,
  signal?: AbortSignal
): Promise<T> {
  let response = await send(method, path, body, signal);

  // Rotas /auth/* tratam o 401 por conta própria (credenciais inválidas, refresh recusado).
  if (response.status === 401 && authHandlers && !path.startsWith(AUTH_PATH_PREFIX)) {
    if (await refreshOnce()) {
      response = await send(method, path, body, signal);
    }

    if (response.status === 401) {
      authHandlers.onUnauthorized();
    }
  }

  return parseResponse<T>(response);
}

export const http = {
  get: <T>(path: string, signal?: AbortSignal) => request<T>('GET', path, undefined, signal),
  post: <T>(path: string, body: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
  patch: <T>(path: string, body: unknown) => request<T>('PATCH', path, body),
  delete: (path: string) => request<void>('DELETE', path)
};
