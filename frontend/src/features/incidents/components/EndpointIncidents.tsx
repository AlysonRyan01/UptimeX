import { useState } from 'react';
import pageStyles from '../../../styles/page.module.css';
import { useEndpointIncidents } from '../hooks/useIncidents';
import { IncidentList } from './IncidentList';

const PAGE_SIZE = 10;

export function EndpointIncidents({ endpointId }: { endpointId: string }) {
  const [page, setPage] = useState(1);
  const ongoing = useEndpointIncidents(endpointId, { status: 'open', pageSize: 1 });
  const history = useEndpointIncidents(endpointId, { page, pageSize: PAGE_SIZE });
  const current = ongoing.data?.items[0];

  return (
    <>
      {current ? (
        <div className={pageStyles.card} role="status">
          <div className={pageStyles.cardBody}>
            <h2>Incidente em andamento</h2>
            <p>
              {current.monitoringPaused
                ? 'Monitoramento pausado: o incidente continua aberto até a reativação ou resolução manual.'
                : (current.failureMessage ?? 'O endpoint está offline.')}
            </p>
          </div>
        </div>
      ) : null}

      <div className={pageStyles.card}>
        <div className={pageStyles.cardBody}>
          <h2>Histórico de incidentes</h2>
        </div>
        <IncidentList
          data={history.data}
          isPending={history.isPending}
          error={history.error}
          onRetry={() => void history.refetch()}
          page={page}
          onPageChange={setPage}
          hasFilters={false}
          showEndpoint={false}
        />
      </div>
    </>
  );
}
