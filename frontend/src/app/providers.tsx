import { useState, type ReactNode } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ToastProvider } from '../components/ui/Toast';
import { AuthProvider } from '../features/auth/AuthProvider';
import type { AuthResult } from '../features/auth/api/authApi';

export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
        refetchOnWindowFocus: false,
        staleTime: 5_000
      },
      mutations: {
        retry: false
      }
    }
  });
}

interface ProvidersProps {
  children: ReactNode;
  queryClient?: QueryClient;
  initialSession?: AuthResult | null;
}

export function Providers({ children, queryClient, initialSession }: ProvidersProps) {
  const [client] = useState(() => queryClient ?? createQueryClient());

  return (
    <QueryClientProvider client={client}>
      <ToastProvider>
        <AuthProvider initialSession={initialSession}>{children}</AuthProvider>
      </ToastProvider>
    </QueryClientProvider>
  );
}
