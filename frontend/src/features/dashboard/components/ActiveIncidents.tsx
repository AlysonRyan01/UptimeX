import { Link } from 'react-router-dom';
import { Badge } from '../../../components/ui/Badge';
import { formatDateTime } from '../../../lib/format/dateTime';
import pageStyles from '../../../styles/page.module.css';
import { formatDuration } from '../../incidents/components/IncidentList';
import type { ActiveIncident } from '../api/dashboardApi';
import styles from './DashboardLists.module.css';

export function ActiveIncidents({ incidents, total }: { incidents: ActiveIncident[]; total: number }) {
  return (
    <section className={pageStyles.card} aria-labelledby="incidentes-ativos">
      <div className={styles.header}>
        <h2 id="incidentes-ativos" className={styles.title}>
          Incidentes ativos
        </h2>
        <Link to="/incidents">Ver todos os incidentes</Link>
      </div>
      {incidents.length === 0 ? (
        <p className={styles.empty}>Nenhum incidente em andamento. Tudo certo por aqui.</p>
      ) : (
        <div className={pageStyles.tableWrap}>
          <table className={pageStyles.table}>
            <thead>
              <tr>
                <th scope="col">Endpoint</th>
                <th scope="col">Início</th>
                <th scope="col">Duração</th>
                <th scope="col">Motivo</th>
              </tr>
            </thead>
            <tbody>
              {incidents.map((incident) => (
                <tr key={incident.id}>
                  <td>
                    <Link to={`/endpoints/${incident.endpointId}`}>{incident.endpointName}</Link>
                    {incident.monitoringPaused ? (
                      <>
                        {' '}
                        <Badge>Monitoramento pausado</Badge>
                      </>
                    ) : null}
                  </td>
                  <td>{formatDateTime(incident.startedAtUtc)}</td>
                  <td>{formatDuration(incident.durationSeconds)}</td>
                  <td>{incident.failureReason ?? '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {total > incidents.length ? (
        <p className={styles.footnote}>
          Mostrando {incidents.length} de {total} incidentes.
        </p>
      ) : null}
    </section>
  );
}
