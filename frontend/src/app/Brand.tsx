import { Link } from 'react-router-dom';
import { EndpointsIcon } from '../components/ui/Icons';
import styles from './Brand.module.css';

export function Brand({ to }: { to: string }) {
  return (
    <Link to={to} className={styles.brand}>
      <span className={styles.mark}>
        <EndpointsIcon />
      </span>
      <span>UptimeX</span>
    </Link>
  );
}
