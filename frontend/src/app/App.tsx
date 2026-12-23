import { NavLink, useNavigate } from 'react-router-dom';
import { Button } from '../components/ui/Button';
import { useAuth } from '../features/auth/AuthProvider';
import { AppRoutes } from './router';
import styles from './App.module.css';

export function App() {
  const { status, user, logout } = useAuth();
  const navigate = useNavigate();
  const isAuthenticated = status === 'authenticated';

  async function handleLogout() {
    await logout();
    navigate('/entrar', { replace: true });
  }

  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <div className={styles.headerInner}>
          <NavLink to={isAuthenticated ? '/endpoints' : '/entrar'} className={styles.brand}>
            <span className={styles.brandMark} aria-hidden="true">
              ⏱
            </span>
            <span>UptimeX</span>
          </NavLink>
          {isAuthenticated ? (
            <>
              <nav className={styles.nav} aria-label="Navegação principal">
                <NavLink
                  to="/endpoints"
                  className={({ isActive }) =>
                    [styles.navLink, isActive ? styles.active : null].filter(Boolean).join(' ')
                  }
                >
                  Endpoints
                </NavLink>
                <NavLink
                  to="/groups"
                  className={({ isActive }) =>
                    [styles.navLink, isActive ? styles.active : null].filter(Boolean).join(' ')
                  }
                >
                  Grupos
                </NavLink>
                <NavLink
                  to="/incidents"
                  className={({ isActive }) =>
                    [styles.navLink, isActive ? styles.active : null].filter(Boolean).join(' ')
                  }
                >
                  Incidentes
                </NavLink>
                <NavLink
                  to="/notifications"
                  className={({ isActive }) =>
                    [styles.navLink, isActive ? styles.active : null].filter(Boolean).join(' ')
                  }
                >
                  Notificações
                </NavLink>
              </nav>
              <div className={styles.userArea}>
                <span className={styles.userName}>{user?.name}</span>
                <Button variant="secondary" onClick={() => void handleLogout()}>
                  Sair
                </Button>
              </div>
            </>
          ) : null}
        </div>
      </header>
      <main className={styles.main}>
        <AppRoutes />
      </main>
    </div>
  );
}
