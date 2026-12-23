import { useState } from 'react';
import { Select } from '../../../components/ui/Select';
import { TextField } from '../../../components/ui/TextField';
import pageStyles from '../../../styles/page.module.css';
import { useEndpoints } from '../../endpoints/hooks/useEndpoints';
import type { IncidentListParams, IncidentStatusFilter } from '../api/incidentsApi';
import { IncidentList } from '../components/IncidentList';
import { AvailabilityCard } from '../components/AvailabilityCard';
import { useIncidents } from '../hooks/useIncidents';

const PAGE_SIZE = 20;

function toIso(localValue: string): string | undefined {
  if (!localValue) {
    return undefined;
  }

  const date = new Date(localValue);
  return Number.isNaN(date.getTime()) ? undefined : date.toISOString();
}

export function IncidentListPage() {
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState('');
  const [endpointId, setEndpointId] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');

  const endpoints = useEndpoints({ page: 1, pageSize: 100 });
  const params: IncidentListParams = {
    page,
    pageSize: PAGE_SIZE,
    status: status === 'open' || status === 'closed' ? (status as IncidentStatusFilter) : undefined,
    endpointId: endpointId || undefined,
    from: toIso(from),
    to: toIso(to)
  };

  const query = useIncidents(params);
  const hasFilters = status !== '' || endpointId !== '' || from !== '' || to !== '';
  const change = (setter: (value: string) => void) => (value: string) => {
    setter(value);
    setPage(1);
  };

  return (
    <section className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <p className={pageStyles.eyebrow}>Monitoramento</p>
          <h1 className={pageStyles.title}>Incidentes</h1>
        </div>
      </div>

      <AvailabilityCard />

      <div className={pageStyles.card}>
        <div className={pageStyles.cardBody}>
          <Select label="Situação" value={status} onChange={(e) => change(setStatus)(e.target.value)}>
            <option value="">Todas</option>
            <option value="open">Em andamento</option>
            <option value="closed">Encerrados</option>
          </Select>
          <Select
            label="Endpoint"
            value={endpointId}
            onChange={(e) => change(setEndpointId)(e.target.value)}
          >
            <option value="">Todos</option>
            {(endpoints.data?.items ?? []).map((endpoint) => (
              <option key={endpoint.id} value={endpoint.id}>
                {endpoint.name}
              </option>
            ))}
          </Select>
          <TextField
            label="De"
            type="datetime-local"
            value={from}
            onChange={(e) => change(setFrom)(e.target.value)}
          />
          <TextField
            label="Até"
            type="datetime-local"
            value={to}
            onChange={(e) => change(setTo)(e.target.value)}
          />
        </div>
        <IncidentList
          data={query.data}
          isPending={query.isPending}
          error={query.error}
          onRetry={() => void query.refetch()}
          page={page}
          onPageChange={setPage}
          hasFilters={hasFilters}
        />
      </div>
    </section>
  );
}
