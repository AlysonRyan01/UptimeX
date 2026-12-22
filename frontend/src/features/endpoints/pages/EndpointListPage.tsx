import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Badge } from '../../../components/ui/Badge';
import { Button } from '../../../components/ui/Button';
import { EmptyState } from '../../../components/ui/EmptyState';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import { useGroups } from '../../groups/hooks/useGroups';
import { HEALTH_STATES, type EndpointListParams } from '../api/endpointsApi';
import { EndpointFilters } from '../components/EndpointFilters';
import { EndpointStatusBadge } from '../components/EndpointStatusBadge';
import { formatRelativeTime } from '../../../lib/format/dateTime';
import { useEndpoints } from '../hooks/useEndpoints';

const PAGE_SIZE = 20;

export function EndpointListPage() {
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState('');
  const [group, setGroup] = useState('');
  const [state, setState] = useState('');

  const groupsQuery = useGroups();
  const params: EndpointListParams = {
    page,
    pageSize: PAGE_SIZE,
    search: search.trim() || undefined,
    groupId: group !== '' && group !== 'ungrouped' ? group : undefined,
    ungrouped: group === 'ungrouped' ? true : undefined,
    isActive: status === '' ? undefined : status === 'true',
    state: HEALTH_STATES.find((item) => item === state)
  };

  const endpointsQuery = useEndpoints(params);
  const hasFilters = search.trim() !== '' || status !== '' || group !== '' || state !== '';

  const handleSearchChange = (value: string) => {
    setSearch(value);
    setPage(1);
  };

  const handleStatusChange = (value: string) => {
    setStatus(value);
    setPage(1);
  };

  const handleStateChange = (value: string) => {
    setState(value);
    setPage(1);
  };

  const handleGroupChange = (value: string) => {
    setGroup(value);
    setPage(1);
  };

  const data = endpointsQuery.data;

  return (
    <section className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <p className={pageStyles.eyebrow}>Monitoramento</p>
          <h1 className={pageStyles.title}>Endpoints</h1>
          <p className={pageStyles.subtitle}>
            Cadastre e acompanhe as APIs monitoradas do seu workspace.
          </p>
        </div>
        <div className={pageStyles.actions}>
          <Link to="/endpoints/new" className={pageStyles.primaryLink}>
            Novo endpoint
          </Link>
        </div>
      </div>

      <div className={pageStyles.card}>
        <EndpointFilters
          search={search}
          status={status}
          group={group}
          state={state}
          groups={groupsQuery.data?.items ?? []}
          onSearchChange={handleSearchChange}
          onStatusChange={handleStatusChange}
          onGroupChange={handleGroupChange}
          onStateChange={handleStateChange}
        />

        {endpointsQuery.isPending ? (
          <p className={pageStyles.loading} role="status">
            Carregando endpoints...
          </p>
        ) : endpointsQuery.isError ? (
          <div className={pageStyles.cardBody}>
            <div className={pageStyles.errorBox} role="alert">
              <span>{getErrorMessage(endpointsQuery.error)}</span>
              <Button variant="secondary" onClick={() => void endpointsQuery.refetch()}>
                Tentar novamente
              </Button>
            </div>
          </div>
        ) : !data || data.items.length === 0 ? (
          <EmptyState
            title={hasFilters ? 'Nenhum endpoint encontrado' : 'Nenhum endpoint cadastrado'}
            description={
              hasFilters
                ? 'Tente ajustar a busca ou remover os filtros aplicados.'
                : 'Cadastre o primeiro endpoint para começar a acompanhar suas APIs.'
            }
            action={
              hasFilters ? (
                <Button
                  variant="secondary"
                  onClick={() => {
                    setSearch('');
                    setStatus('');
                    setGroup('');
                    setState('');
                    setPage(1);
                  }}
                >
                  Limpar filtros
                </Button>
              ) : (
                <Link to="/endpoints/new" className={pageStyles.primaryLink}>
                  Cadastrar endpoint
                </Link>
              )
            }
          />
        ) : (
          <>
            <div className={pageStyles.tableWrap}>
              <table className={pageStyles.table}>
                <thead>
                  <tr>
                    <th>Nome</th>
                    <th>URL</th>
                    <th>Método</th>
                    <th>Grupo</th>
                    <th>Estado</th>
                    <th>Última verificação</th>
                    <th>Intervalo</th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((endpoint) => (
                    <tr key={endpoint.id}>
                      <td>
                        <Link
                          to={`/endpoints/${endpoint.id}`}
                          className={pageStyles.cellStrong}
                        >
                          {endpoint.name}
                        </Link>
                      </td>
                      <td className={pageStyles.cellMuted}>{endpoint.url}</td>
                      <td>
                        <Badge tone="info">{endpoint.method}</Badge>
                      </td>
                      <td>
                        {endpoint.group ? (
                          <Badge tone="info">{endpoint.group.name}</Badge>
                        ) : (
                          <span className={pageStyles.cellMuted}>Sem grupo</span>
                        )}
                      </td>
                      <td>
                        <EndpointStatusBadge state={endpoint.health.state} />
                      </td>
                      <td className={pageStyles.cellMuted}>
                        {endpoint.health.lastCheckAt
                          ? formatRelativeTime(endpoint.health.lastCheckAt)
                          : endpoint.health.state === 'Paused'
                            ? '—'
                            : 'Aguardando'}
                      </td>
                      <td>{endpoint.intervalSeconds}s</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div className={pageStyles.pagination}>
              <span className={pageStyles.paginationInfo}>
                Mostrando {data.items.length} de {data.totalItems}{' '}
                {data.totalItems === 1 ? 'endpoint' : 'endpoints'}
              </span>
              {data.totalPages > 1 ? (
                <nav className={pageStyles.paginationControls} aria-label="Paginação">
                  <Button
                    variant="secondary"
                    disabled={page <= 1}
                    onClick={() => setPage((current) => Math.max(1, current - 1))}
                  >
                    Anterior
                  </Button>
                  <span className={pageStyles.pageIndicator}>
                    Página {data.page} de {data.totalPages}
                  </span>
                  <Button
                    variant="secondary"
                    disabled={page >= data.totalPages}
                    onClick={() => setPage((current) => current + 1)}
                  >
                    Próxima
                  </Button>
                </nav>
              ) : null}
            </div>
          </>
        )}
      </div>
    </section>
  );
}
