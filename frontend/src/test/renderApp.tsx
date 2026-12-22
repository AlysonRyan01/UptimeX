import { QueryClient } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import type { ReactNode } from 'react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AppRoutes } from '../app/router';
import { createQueryClient, Providers } from '../app/providers';

export function renderApp(initialEntries: string[] = ['/']) {
  const queryClient = createQueryClient();
  queryClient.setDefaultOptions({
    queries: { retry: false, staleTime: 0, gcTime: 0, refetchOnWindowFocus: false },
    mutations: { retry: false }
  });

  return {
    queryClient,
    ...render(
      <MemoryRouter initialEntries={initialEntries}>
        <Providers queryClient={queryClient}>
          <AppRoutes />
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
        <Providers queryClient={queryClient}>{ui}</Providers>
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
        <Providers queryClient={queryClient}>
          <Routes>
            <Route path={path} element={element} />
          </Routes>
        </Providers>
      </MemoryRouter>
    )
  };
}
