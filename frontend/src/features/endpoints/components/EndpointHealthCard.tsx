import pageStyles from '../../../styles/page.module.css';
import { formatDateTime } from '../../../lib/format/dateTime';
import type { EndpointHealthDto } from '../api/endpointsApi';
import { EndpointStatusBadge } from './EndpointStatusBadge';
import styles from './EndpointHealthCard.module.css';

export function EndpointHealthCard({ health }: { health: EndpointHealthDto }) {
  return (
    <div className={pageStyles.card}>
      <div className={pageStyles.cardBody}>
        <div className={styles.header}>
          <h2 className={styles.title}>Estado atual</h2>
          <EndpointStatusBadge state={health.state} />
        </div>
        <dl className={pageStyles.definitionGrid}>
          <div className={pageStyles.definitionItem}>
            <dt className={pageStyles.definitionTerm}>Última verificação</dt>
            <dd className={pageStyles.definitionValue}>
              {health.lastCheckAt ? formatDateTime(health.lastCheckAt) : 'Ainda não verificado'}
            </dd>
          </div>
          <div className={pageStyles.definitionItem}>
            <dt className={pageStyles.definitionTerm}>Último resultado</dt>
            <dd className={pageStyles.definitionValue}>
              {health.lastCheckSucceeded === null
                ? '—'
                : health.lastCheckSucceeded
                  ? `Sucesso${health.lastStatusCode ? ` (HTTP ${health.lastStatusCode})` : ''}`
                  : (health.lastFailureMessage ?? 'Falha')}
            </dd>
          </div>
          <div className={pageStyles.definitionItem}>
            <dt className={pageStyles.definitionTerm}>Tempo de resposta</dt>
            <dd className={pageStyles.definitionValue}>
              {health.lastResponseTimeMs === null ? '—' : `${health.lastResponseTimeMs} ms`}
            </dd>
          </div>
          <div className={pageStyles.definitionItem}>
            <dt className={pageStyles.definitionTerm}>Falhas consecutivas</dt>
            <dd className={pageStyles.definitionValue}>{health.consecutiveFailures}</dd>
          </div>
          <div className={pageStyles.definitionItem}>
            <dt className={pageStyles.definitionTerm}>Estado desde</dt>
            <dd className={pageStyles.definitionValue}>{formatDateTime(health.lastStateChangedAt)}</dd>
          </div>
        </dl>
      </div>
    </div>
  );
}
