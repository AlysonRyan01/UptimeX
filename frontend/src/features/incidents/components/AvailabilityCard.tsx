import { useMemo, useState } from 'react';
import { Button } from '../../../components/ui/Button';
import { Select } from '../../../components/ui/Select';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import { useAvailability } from '../hooks/useIncidents';
import { formatDuration } from './IncidentList';
import styles from './AvailabilityCard.module.css';

const PERIODS = [
  { value: '24h', label: 'Últimas 24 horas', hours: 24 },
  { value: '7d', label: 'Últimos 7 dias', hours: 24 * 7 },
  { value: '30d', label: 'Últimos 30 dias', hours: 24 * 30 }
] as const;

interface AvailabilityCardProps {
  /** Sem `endpointId`, mostra a disponibilidade da organização. */
  endpointId?: string;
}

export function AvailabilityCard({ endpointId }: AvailabilityCardProps) {
  const [period, setPeriod] = useState<(typeof PERIODS)[number]['value']>('24h');
  const hours = PERIODS.find((item) => item.value === period)?.hours ?? 24;

  const params = useMemo(() => {
    const to = new Date();
    to.setSeconds(0, 0);
    return { from: new Date(to.getTime() - hours * 3_600_000).toISOString(), to: to.toISOString() };
  }, [hours]);

  const query = useAvailability(endpointId, params);
  const data = query.data;

  return (
    <div className={pageStyles.card}>
      <div className={pageStyles.cardBody}>
        <div className={styles.header}>
          <h2 className={styles.title}>
            {endpointId ? 'Disponibilidade' : 'Disponibilidade da organização'}
          </h2>
          <Select
            label="Período"
            value={period}
            onChange={(event) => setPeriod(event.target.value as typeof period)}
          >
            {PERIODS.map((item) => (
              <option key={item.value} value={item.value}>
                {item.label}
              </option>
            ))}
          </Select>
        </div>

        {query.isPending ? (
          <p className={pageStyles.loading} role="status">
            Carregando disponibilidade...
          </p>
        ) : query.isError || !data ? (
          <div className={pageStyles.errorBox} role="alert">
            <span>{getErrorMessage(query.error)}</span>
            <Button variant="secondary" onClick={() => void query.refetch()}>
              Tentar novamente
            </Button>
          </div>
        ) : (
          <>
            <p className={styles.percent}>
              {data.availabilityPercent === null
                ? 'Sem dados'
                : `${data.availabilityPercent.toFixed(2).replace('.', ',')}%`}
            </p>
            <dl className={styles.details}>
              <div>
                <dt>Incidentes</dt>
                <dd>{data.incidentCount}</dd>
              </div>
              <div>
                <dt>Tempo indisponível</dt>
                <dd>{formatDuration(data.downtimeSeconds)}</dd>
              </div>
              {data.endpointsConsidered !== undefined && data.endpointsConsidered !== null ? (
                <div>
                  <dt>Endpoints considerados</dt>
                  <dd>{data.endpointsConsidered}</dd>
                </div>
              ) : null}
            </dl>
          </>
        )}
      </div>
    </div>
  );
}
