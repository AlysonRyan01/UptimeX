import { useQueryClient } from '@tanstack/react-query';
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode
} from 'react';
import { setAuthHandlers, setAuthToken } from '../../lib/http/client';
import { authApi, type AuthResult, type AuthUser } from './api/authApi';

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous';

interface AuthContextValue {
  status: AuthStatus;
  user: AuthUser | null;
  signIn: (result: AuthResult) => void;
  /** Encerra a sessão no servidor (best effort) e limpa o estado local. */
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

/** Em desenvolvimento, `VITE_DEV_AUTH=true` dispensa o login e usa os cabeçalhos X-Dev-*. */
const devAuthEnabled = import.meta.env.DEV && import.meta.env.VITE_DEV_AUTH === 'true';

const devUser: AuthUser = {
  id: import.meta.env.VITE_DEV_USER_ID ?? 'dev-user',
  name: 'Usuário de desenvolvimento',
  email: 'dev@uptimex.local',
  whatsAppNumber: '',
  organization: { id: import.meta.env.VITE_DEV_TENANT_ID ?? 'dev-tenant', name: 'Desenvolvimento' }
};

interface AuthProviderProps {
  children: ReactNode;
  /** Sessão inicial: resultado (autenticado), `null` (anônimo) ou ausente (restaura via refresh). */
  initialSession?: AuthResult | null;
}

export function AuthProvider({ children, initialSession }: AuthProviderProps) {
  const queryClient = useQueryClient();
  const [state, setState] = useState<{ status: AuthStatus; user: AuthUser | null }>(() => {
    if (devAuthEnabled) {
      return { status: 'authenticated', user: devUser };
    }

    if (initialSession) {
      // O token precisa estar disponível antes das primeiras requisições dos filhos.
      setAuthToken(initialSession.accessToken);
      return { status: 'authenticated', user: initialSession.user };
    }

    return { status: initialSession === null ? 'anonymous' : 'loading', user: null };
  });
  const statusRef = useRef(state.status);
  statusRef.current = state.status;

  const signIn = useCallback((result: AuthResult) => {
    setAuthToken(result.accessToken);
    setState({ status: 'authenticated', user: result.user });
  }, []);

  const clearSession = useCallback(() => {
    setAuthToken(null);
    // Evita que dados da sessão anterior apareçam para outro usuário.
    queryClient.clear();
    setState({ status: 'anonymous', user: null });
  }, [queryClient]);

  const logout = useCallback(async () => {
    try {
      await authApi.logout();
    } catch {
      // Mesmo sem conseguir avisar o servidor, a sessão local é encerrada.
    }

    clearSession();
  }, [clearSession]);

  // Renovação transparente usada pelo cliente HTTP ao receber 401.
  useEffect(() => {
    if (devAuthEnabled) {
      return;
    }

    setAuthHandlers({
      refresh: async () => {
        const result = await authApi.refresh();
        signIn(result);
        return true;
      },
      onUnauthorized: () => {
        if (statusRef.current === 'authenticated') {
          clearSession();
        }
      }
    });

    return () => setAuthHandlers(null);
  }, [signIn, clearSession]);

  // Restauração silenciosa da sessão ao carregar a página.
  useEffect(() => {
    if (state.status !== 'loading') {
      return;
    }

    let cancelled = false;
    authApi
      .refresh()
      .then((result) => {
        if (!cancelled) {
          signIn(result);
        }
      })
      .catch(() => {
        if (!cancelled) {
          clearSession();
        }
      });

    return () => {
      cancelled = true;
    };
  }, [state.status, signIn, clearSession]);

  const value = useMemo<AuthContextValue>(
    () => ({ status: state.status, user: state.user, signIn, logout }),
    [state, signIn, logout]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth deve ser usado dentro de AuthProvider.');
  }

  return context;
}
