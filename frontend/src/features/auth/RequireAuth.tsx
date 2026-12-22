import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from './AuthProvider';

function LoadingScreen() {
  return (
    <p role="status" aria-live="polite">
      Carregando...
    </p>
  );
}

/** Protege as rotas internas: sem sessão, redireciona para o login guardando o destino. */
export function RequireAuth() {
  const { status } = useAuth();
  const location = useLocation();

  if (status === 'loading') {
    return <LoadingScreen />;
  }

  if (status === 'anonymous') {
    return <Navigate to="/entrar" replace state={{ from: location }} />;
  }

  return <Outlet />;
}

/** Rotas públicas (login, cadastro): quem já tem sessão vai para a área autenticada. */
export function PublicOnly() {
  const { status } = useAuth();

  if (status === 'loading') {
    return <LoadingScreen />;
  }

  if (status === 'authenticated') {
    return <Navigate to="/endpoints" replace />;
  }

  return <Outlet />;
}
