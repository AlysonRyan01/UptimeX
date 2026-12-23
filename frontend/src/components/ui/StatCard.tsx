import type { ReactNode } from 'react';
import styles from './StatCard.module.css';

interface StatCardProps {
  icon: ReactNode;
  label: string;
  value: ReactNode;
  hint?: string;
  tone?: 'primary' | 'success' | 'danger';
}

export function StatCard({ icon, label, value, hint, tone = 'primary' }: StatCardProps) {
  return (
    <div className={styles.card} role="group" aria-label={label}>
      <span className={[styles.icon, styles[tone]].join(' ')}>{icon}</span>
      <div className={styles.text}>
        <span className={styles.label}>{label}</span>
        <strong className={styles.value}>{value}</strong>
        {hint ? <span className={styles.hint}>{hint}</span> : null}
      </div>
    </div>
  );
}
