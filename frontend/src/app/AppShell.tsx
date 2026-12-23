import { useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '../features/auth/AuthProvider';
import { Brand } from './Brand';
import { Sidebar } from './Sidebar';
import { Topbar } from './Topbar';
import styles from './App.module.css';

export function AppShell({ children }: { children: ReactNode }) {
  const { status, user, logout } = useAuth();
  const navigate = useNavigate();
  const [isMenuOpen, setMenuOpen] = useState(false);

  async function handleLogout() {
    await logout();
    navigate('/entrar', { replace: true });
  }

  if (status !== 'authenticated') {
    return (
      <div className={styles.anonymous}>
        <div className={styles.anonymousBrand}>
          <Brand to="/entrar" />
        </div>
        <main className={styles.main}>{children}</main>
      </div>
    );
  }

  return (
    <div className={styles.shell}>
      <Sidebar isOpen={isMenuOpen} onClose={() => setMenuOpen(false)} />
      <div className={styles.content}>
        <Topbar
          userName={user?.name}
          isMenuOpen={isMenuOpen}
          onOpenMenu={() => setMenuOpen(true)}
          onLogout={() => void handleLogout()}
        />
        <main className={styles.main}>{children}</main>
      </div>
    </div>
  );
}
