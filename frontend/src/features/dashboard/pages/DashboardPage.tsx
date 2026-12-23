import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { EmptyState } from '../../../components/ui/EmptyState';
import {
  AlertIcon,
  CheckIcon,
  ClockIcon,
  EndpointsIcon,
  IncidentsIcon
} from '../../../components/ui/Icons';
import { Select } from '../../../components/ui/Select';
import { StatCard } from '../../../components/ui/StatCard';
import { formatDateTime } from '../../../lib/format/dateTime';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import type { Dashboard, DashboardPeriod } from '../api/dashboardApi';
import { ActiveIncidents } from '../components/ActiveIncidents';
import { RecentChecks } from '../components/RecentChecks';
import { useDashboard } from '../hooks/useDashboard';
import { useDashboardLive } from '../hooks/useDashboardLive';
import styles from './DashboardPage.module.css';

const PERIODS: { value: DashboardPeriod; label: string }[] = [
  { value: '24h', label: 'Últimas 24 horas' },
  { value: '7d', label: 'Últimos 7 dias' },
  { value: '30d', label: 'Últimos 30 dias' }
];

export function DashboardPage() {
  const [period, setPeriod] = useState<DashboardPeriod>('24h');
  const { isStale, pollInterval } = useDashboardLive();
  const query = useDashboard(period, pollInterval);
  const data = query.data;
  const updatedAt = data ? formatDateTime(new Date(query.dataUpdatedAt).toISOString()) : null;

  return (
    <div className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <h1 className={pageStyles.title}>Dashboard</h1>
          <p className={pageStyles.subtitle}>
            {updatedAt ? `Última atualização: ${updatedAt}` : 'Visão geral da sua organização.'}
          </p>
        </div>
        <Select
          label="Período"
          value={period}
          onChange={(event) => setPeriod(event.target.value as DashboardPeriod)}
        >
          {PERIODS.map((item) => (
            <option key={item.value} value={item.value}>
              {item.label}
            </option>
          ))}
        </Select>
      </div>

      {data && (isStale || query.isRefetchError) ? (
        <p className={styles.stale} role="status">
          Atualização em tempo real indisponível. Os dados podem estar desatualizados.
        </p>
      ) : null}

      {data ? (
        <DashboardContent data={data} />
      ) : query.isError ? (
        <div className={pageStyles.errorBox} role="alert">
          <span>{getErrorMessage(query.error)}</span>
          <Button variant="secondary" onClick={() => void query.refetch()}>
            Tentar novamente
          </Button>
        </div>
      ) : (
        <p className={pageStyles.loading} role="status">
          Carregando dashboard...
        </p>
      )}
    </div>
  );
}

function DashboardContent({ data }: { data: Dashboard }) {
  const { endpoints } = data;

  if (endpoints.total === 0) {
    return (
      <div className={pageStyles.card}>
        <EmptyState
          title="Nenhum endpoint monitorado"
          description="Cadastre o primeiro endpoint para acompanhar a disponibilidade dele aqui."
          action={
            <Link to="/endpoints/new" className={pageStyles.primaryLink}>
              Cadastrar endpoint
            </Link>
          }
        />
      </div>
    );
  }

  return (
    <>
      <div className={styles.stats}>
        <StatCard
          icon={<EndpointsIcon />}
          label="Endpoints monitorados"
          value={endpoints.total}
          hint={`${endpoints.waiting} aguardando · ${endpoints.paused} pausados`}
        />
        <StatCard icon={<CheckIcon />} label="Online" value={endpoints.online} tone="success" />
        <StatCard icon={<AlertIcon />} label="Offline" value={endpoints.offline} tone="danger" />
        <StatCard
          icon={<IncidentsIcon />}
          label="Incidentes ativos"
          value={data.activeIncidentCount}
          tone={data.activeIncidentCount > 0 ? 'danger' : 'primary'}
        />
        <StatCard
          icon={<CheckIcon />}
          label="Disponibilidade geral"
          value={
            data.availabilityPercent === null
              ? 'Sem dados'
              : `${data.availabilityPercent.toFixed(2).replace('.', ',')}%`
          }
        />
        <StatCard
          icon={<ClockIcon />}
          label="Tempo médio de resposta"
          value={
            data.averageResponseTimeMs === null
              ? 'Sem dados'
              : `${Math.round(data.averageResponseTimeMs)} ms`
          }
        />
      </div>
      <div className={styles.lists}>
        <ActiveIncidents incidents={data.activeIncidents} total={data.activeIncidentCount} />
        <RecentChecks checks={data.recentChecks} />
      </div>
    </>
  );
}
