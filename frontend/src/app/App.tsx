import { NavLink } from 'react-router-dom';
import { AppRoutes } from './router';
import styles from './App.module.css';

export function App() {
  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <div className={styles.headerInner}>
          <NavLink to="/endpoints" className={styles.brand}>
            <span className={styles.brandMark} aria-hidden="true">
              ⏱
            </span>
            <span>UptimeX</span>
          </NavLink>
          <nav className={styles.nav} aria-label="Navegação principal">
            <NavLink
              to="/endpoints"
              className={({ isActive }) => [styles.navLink, isActive ? styles.active : null].filter(Boolean).join(' ')}
            >
              Endpoints
            </NavLink>
            <NavLink
              to="/groups"
              className={({ isActive }) => [styles.navLink, isActive ? styles.active : null].filter(Boolean).join(' ')}
            >
              Grupos
            </NavLink>
          </nav>
        </div>
      </header>
      <main className={styles.main}>
        <AppRoutes />
      </main>
    </div>
  );
}
