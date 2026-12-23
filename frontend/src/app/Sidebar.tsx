import { NavLink } from 'react-router-dom';
import { CloseIcon } from '../components/ui/Icons';
import { Brand } from './Brand';
import { NAVIGATION } from './navigation';
import styles from './Sidebar.module.css';

interface SidebarProps {
  isOpen: boolean;
  onClose: () => void;
}

export function Sidebar({ isOpen, onClose }: SidebarProps) {
  return (
    <>
      {isOpen ? <div className={styles.backdrop} onClick={onClose} aria-hidden="true" /> : null}
      <aside
        id="menu-principal"
        className={[styles.sidebar, isOpen ? styles.open : null].filter(Boolean).join(' ')}
        data-open={isOpen}
      >
        <div className={styles.top}>
          <Brand to="/" />
          <button type="button" className={styles.close} onClick={onClose} aria-label="Fechar menu">
            <CloseIcon />
          </button>
        </div>
        <nav className={styles.nav} aria-label="Navegação principal">
          {NAVIGATION.map(({ to, label, Icon }) => (
            <NavLink
              key={to}
              to={to}
              end={to === '/'}
              onClick={onClose}
              className={({ isActive }) =>
                [styles.link, isActive ? styles.active : null].filter(Boolean).join(' ')
              }
            >
              <Icon />
              <span>{label}</span>
            </NavLink>
          ))}
        </nav>
      </aside>
    </>
  );
}
