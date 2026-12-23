import { Link } from 'react-router-dom';
import { Badge } from '../../../components/ui/Badge';
import { Button } from '../../../components/ui/Button';
import { EmptyState } from '../../../components/ui/EmptyState';
import { formatDateTime } from '../../../lib/format/dateTime';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import type { IncidentPageDto } from '../api/incidentsApi';
import { IncidentStatusBadge } from './IncidentStatusBadge';
import { IncidentActions } from './IncidentActions';

export interface IncidentListProps {
  data: IncidentPageDto | undefined;
  isPending: boolean;
  error: unknown;
  onRetry: () => void;
  page: number;
  onPageChange: (page: number) => void;
  hasFilters: boolean;
  showEndpoint?: boolean;
}

export function formatDuration(totalSeconds: number): string {
  if (totalSeconds < 60) {
    return `${totalSeconds} s`;
  }

  const minutes = Math.floor(totalSeconds / 60);
  if (minutes < 60) {
    return `${minutes} min`;
  }

  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (hours < 24) {
    return rest === 0 ? `${hours} h` : `${hours} h ${rest} min`;
  }

  const days = Math.floor(hours / 24);
  const restHours = hours % 24;
  return restHours === 0 ? `${days} d` : `${days} d ${restHours} h`;
}

export function IncidentList({
  data,
  isPending,
  error,
  onRetry,
  page,
  onPageChange,
  hasFilters,
  showEndpoint = true
}: IncidentListProps) {
  if (isPending) {
    return (
      <p className={pageStyles.loading} role="status">
        Carregando incidentes...
      </p>
    );
  }

  if (error || !data) {
    return (
      <div className={pageStyles.cardBody}>
        <div className={pageStyles.errorBox} role="alert">
          <span>{getErrorMessage(error)}</span>
          <Button variant="secondary" onClick={onRetry}>
            Tentar novamente
          </Button>
        </div>
      </div>
    );
  }

  if (data.totalCount === 0) {
    return (
      <EmptyState
        title={hasFilters ? 'Nenhum incidente encontrado' : 'Nenhum incidente registrado'}
        description={
          hasFilters
            ? 'Ajuste os filtros para ver outros incidentes.'
            : 'Quando um endpoint ficar offline, o incidente aparece aqui.'
        }
      />
    );
  }

  const totalPages = Math.max(1, Math.ceil(data.totalCount / data.pageSize));

  return (
    <>
      <div className={pageStyles.tableWrap}>
        <table className={pageStyles.table}>
          <thead>
            <tr>
              {showEndpoint ? <th>Endpoint</th> : null}
              <th>Situação</th>
              <th>Início</th>
              <th>Fim</th>
              <th>Duração</th>
              <th>Motivo</th>
              <th>Descrição</th>
              <th>Ações</th>
            </tr>
          </thead>
          <tbody>
            {data.items.map((item) => (
              <tr key={item.id}>
                {showEndpoint ? (
                  <td>
                    <Link to={`/endpoints/${item.endpointId}`}>{item.endpointName}</Link>
                  </td>
                ) : null}
                <td>
                  <IncidentStatusBadge status={item.status} />
                  {item.monitoringPaused ? <Badge tone="neutral">Pausado</Badge> : null}
                </td>
                <td>{formatDateTime(item.startedAt)}</td>
                <td>{item.endedAt ? formatDateTime(item.endedAt) : '—'}</td>
                <td>
                  {formatDuration(item.durationSeconds)}
                  {item.isOngoing ? <span data-ongoing> em andamento</span> : null}
                </td>
                <td className={pageStyles.cellMuted}>{item.failureMessage ?? '—'}</td>
                <td className={pageStyles.cellMuted}>{item.description ?? '—'}</td>
                <td>
                  <IncidentActions incident={item} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className={pageStyles.pagination}>
        <span className={pageStyles.paginationInfo}>
          {data.totalCount} {data.totalCount === 1 ? 'incidente' : 'incidentes'}
        </span>
        {totalPages > 1 ? (
          <nav className={pageStyles.paginationControls} aria-label="Paginação de incidentes">
            <Button variant="secondary" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
              Anterior
            </Button>
            <span className={pageStyles.pageIndicator}>
              Página {page} de {totalPages}
            </span>
            <Button
              variant="secondary"
              disabled={page >= totalPages}
              onClick={() => onPageChange(page + 1)}
            >
              Próxima
            </Button>
          </nav>
        ) : null}
      </div>
    </>
  );
}
