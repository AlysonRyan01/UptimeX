import { QueryClient } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import type { ReactNode } from 'react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { App } from '../app/App';
import { AppRoutes } from '../app/router';
import { createQueryClient, Providers } from '../app/providers';
import type { AuthResult } from '../features/auth/api/authApi';
import { sampleAuthResult } from './handlers';

interface RenderOptions {
  /** Sessão inicial: um resultado (padrão, usuário autenticado), `null` (deslogado) ou `undefined` para restaurar via refresh. */
  session?: AuthResult | null;
}

function sessionFrom(options?: RenderOptions): AuthResult | null | undefined {
  return options && 'session' in options ? options.session : sampleAuthResult;
}

export function renderApp(initialEntries: string[] = ['/'], options?: RenderOptions) {
  const queryClient = createQueryClient();
  queryClient.setDefaultOptions({
    queries: { retry: false, staleTime: 0, gcTime: 0, refetchOnWindowFocus: false },
    mutations: { retry: false }
  });

  return {
    queryClient,
    ...render(
      <MemoryRouter initialEntries={initialEntries}>
        <Providers queryClient={queryClient} initialSession={sessionFrom(options)}>
          <AppRoutes />
        </Providers>
      </MemoryRouter>
    )
  };
}

/** Renderiza o shell completo (cabeçalho com usuário e botão Sair) mais as rotas. */
export function renderShell(initialEntries: string[] = ['/'], options?: RenderOptions) {
  const queryClient = createQueryClient();

  return {
    queryClient,
    ...render(
      <MemoryRouter initialEntries={initialEntries}>
        <Providers queryClient={queryClient} initialSession={sessionFrom(options)}>
          <App />
        </Providers>
      </MemoryRouter>
    )
  };
}

export function renderWithProviders(ui: ReactNode, queryClient = createQueryClient()) {
  return {
    queryClient,
    ...render(
      <MemoryRouter>
        <Providers queryClient={queryClient} initialSession={sampleAuthResult}>
          {ui}
        </Providers>
      </MemoryRouter>
    )
  };
}

export function renderAtRoute(
  initialEntry: string,
  path: string,
  element: ReactNode,
  queryClient: QueryClient = createQueryClient()
) {
  return {
    queryClient,
    ...render(
      <MemoryRouter initialEntries={[initialEntry]}>
        <Providers queryClient={queryClient} initialSession={sampleAuthResult}>
          <Routes>
            <Route path={path} element={element} />
          </Routes>
        </Providers>
      </MemoryRouter>
    )
  };
}
