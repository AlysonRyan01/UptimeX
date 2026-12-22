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

async function request<T>(
  method: string,
  path: string,
  body?: unknown,
  signal?: AbortSignal
): Promise<T> {
  const hasBody = body !== undefined;
  let response: Response;

  try {
    response = await fetch(`${baseUrl}${path}`, {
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

  return parseResponse<T>(response);
}

export const http = {
  get: <T>(path: string, signal?: AbortSignal) => request<T>('GET', path, undefined, signal),
  post: <T>(path: string, body: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
  patch: <T>(path: string, body: unknown) => request<T>('PATCH', path, body),
  delete: (path: string) => request<void>('DELETE', path)
};
