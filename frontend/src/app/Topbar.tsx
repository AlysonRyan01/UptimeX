import { useLocation } from 'react-router-dom';
import { Button } from '../components/ui/Button';
import { MenuIcon } from '../components/ui/Icons';
import { NAVIGATION } from './navigation';
import styles from './Topbar.module.css';

interface TopbarProps {
  userName?: string;
  isMenuOpen: boolean;
  onOpenMenu: () => void;
  onLogout: () => void;
}

export function Topbar({ userName, isMenuOpen, onOpenMenu, onLogout }: TopbarProps) {
  const { pathname } = useLocation();
  const section = NAVIGATION.find(({ to }) => to !== '/' && pathname.startsWith(to)) ?? NAVIGATION[0];

  return (
    <header className={styles.topbar}>
      <button
        type="button"
        className={styles.menu}
        onClick={onOpenMenu}
        aria-label="Abrir menu"
        aria-controls="menu-principal"
        aria-expanded={isMenuOpen}
      >
        <MenuIcon />
      </button>
      <p className={styles.path}>
        UptimeX / <span>{section.label}</span>
      </p>
      <div className={styles.userArea}>
        <span className={styles.userName}>{userName}</span>
        <Button variant="secondary" onClick={onLogout}>
          Sair
        </Button>
      </div>
    </header>
  );
}
