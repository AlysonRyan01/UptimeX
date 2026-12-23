import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Badge } from '../../../components/ui/Badge';
import { Button } from '../../../components/ui/Button';
import { EmptyState } from '../../../components/ui/EmptyState';
import { getErrorMessage } from '../../../lib/http/errors';
import { ApiError } from '../../../lib/http/problemDetails';
import pageStyles from '../../../styles/page.module.css';
import { CheckHistory } from '../components/CheckHistory';
import { EndpointIncidents } from '../../incidents/components/EndpointIncidents';
import { AvailabilityCard } from '../../incidents/components/AvailabilityCard';
import { MuteEndpointButton } from '../../notifications/components/MuteEndpointButton';
import { EndpointActions } from '../components/EndpointActions';
import { EndpointHealthCard } from '../components/EndpointHealthCard';
import { EndpointStatusBadge } from '../components/EndpointStatusBadge';
import { RunCheckButton } from '../components/RunCheckButton';
import { MANUAL_CHECK_POLL_WINDOW_MS } from '../hooks/useEndpoints';
import { useEndpoint } from '../hooks/useEndpoints';
import styles from './EndpointDetailsPage.module.css';

function formatDateTime(value: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return value;
  }

  return new Intl.DateTimeFormat('pt-BR', {
    dateStyle: 'short',
    timeStyle: 'short'
  }).format(date);
}

export function EndpointDetailsPage() {
  const { id } = useParams<{ id: string }>();
  const endpointQuery = useEndpoint(id);
  const [fastRefresh, setFastRefresh] = useState(false);

  const startFastRefresh = () => {
    setFastRefresh(true);
    window.setTimeout(() => setFastRefresh(false), MANUAL_CHECK_POLL_WINDOW_MS);
  };

  if (endpointQuery.isPending) {
    return (
      <section className={pageStyles.page}>
        <p className={pageStyles.loading} role="status">
          Carregando endpoint...
        </p>
      </section>
    );
  }

  const isNotFound =
    endpointQuery.error instanceof ApiError && endpointQuery.error.status === 404;

  if (endpointQuery.isError || !endpointQuery.data) {
    return (
      <section className={pageStyles.page}>
        <div className={pageStyles.card}>
          {isNotFound ? (
            <EmptyState
              title="Endpoint não encontrado"
              description="O endpoint solicitado não existe ou não está disponível para este workspace."
              action={
                <Link to="/endpoints" className={pageStyles.primaryLink}>
                  Voltar para endpoints
                </Link>
              }
            />
          ) : (
            <div className={pageStyles.cardBody}>
              <div className={pageStyles.errorBox} role="alert">
                <span>{getErrorMessage(endpointQuery.error)}</span>
                <Button variant="secondary" onClick={() => void endpointQuery.refetch()}>
                  Tentar novamente
                </Button>
              </div>
            </div>
          )}
        </div>
      </section>
    );
  }

  const endpoint = endpointQuery.data;

  return (
    <section className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <p className={pageStyles.eyebrow}>Detalhes do endpoint</p>
          <div className={styles.titleRow}>
            <h1 className={pageStyles.title}>{endpoint.name}</h1>
            <EndpointStatusBadge state={endpoint.health.state} />
          </div>
          <p className={pageStyles.subtitle}>{endpoint.url}</p>
        </div>
        <div className={styles.headerActions}>
          <Link to="/endpoints" className={pageStyles.secondaryLink}>
            Voltar
          </Link>
          <RunCheckButton
            endpointId={endpoint.id}
            disabled={!endpoint.isActive}
            onAccepted={startFastRefresh}
          />
          <MuteEndpointButton endpointId={endpoint.id} />
          <EndpointActions endpoint={endpoint} />
        </div>
      </div>

      <EndpointHealthCard health={endpoint.health} />

      <div className={pageStyles.card}>
        <div className={pageStyles.cardBody}>
          <h2 className={styles.sectionTitle}>Configuração</h2>
          <dl className={pageStyles.definitionGrid}>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>URL</dt>
              <dd className={pageStyles.definitionValue}>{endpoint.url}</dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Método HTTP</dt>
              <dd className={pageStyles.definitionValue}>
                <Badge tone="info">{endpoint.method}</Badge>
              </dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Intervalo de monitoramento</dt>
              <dd className={pageStyles.definitionValue}>{endpoint.intervalSeconds} segundos</dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Timeout</dt>
              <dd className={pageStyles.definitionValue}>{endpoint.timeoutSeconds} segundos</dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Códigos HTTP esperados</dt>
              <dd className={styles.codeList}>
                {endpoint.expectedStatusCodes.map((code) => (
                  <Badge key={code} tone="success">
                    {code}
                  </Badge>
                ))}
              </dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Grupo</dt>
              <dd className={pageStyles.definitionValue}>
                {endpoint.group ? (
                  <Badge tone="info">{endpoint.group.name}</Badge>
                ) : (
                  <span className={pageStyles.cellMuted}>Sem grupo</span>
                )}
              </dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Status do monitoramento</dt>
              <dd className={pageStyles.definitionValue}>
                <Badge tone={endpoint.isActive ? 'success' : 'neutral'}>
                  {endpoint.isActive ? 'Ativo' : 'Inativo'}
                </Badge>
              </dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Criado em</dt>
              <dd className={pageStyles.definitionValue}>{formatDateTime(endpoint.createdAt)}</dd>
            </div>
            <div className={pageStyles.definitionItem}>
              <dt className={pageStyles.definitionTerm}>Atualizado em</dt>
              <dd className={pageStyles.definitionValue}>{formatDateTime(endpoint.updatedAt)}</dd>
            </div>
          </dl>
        </div>
      </div>

      <AvailabilityCard endpointId={endpoint.id} />

      <EndpointIncidents endpointId={endpoint.id} />

      <CheckHistory endpointId={endpoint.id} fastRefresh={fastRefresh} />
    </section>
  );
}
