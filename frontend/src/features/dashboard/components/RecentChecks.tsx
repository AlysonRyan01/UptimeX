import { Link } from 'react-router-dom';
import { Badge } from '../../../components/ui/Badge';
import { formatDateTime } from '../../../lib/format/dateTime';
import pageStyles from '../../../styles/page.module.css';
import type { RecentCheck } from '../api/dashboardApi';
import styles from './DashboardLists.module.css';

export function RecentChecks({ checks }: { checks: RecentCheck[] }) {
  return (
    <section className={pageStyles.card} aria-labelledby="ultimas-verificacoes">
      <div className={styles.header}>
        <h2 id="ultimas-verificacoes" className={styles.title}>
          Últimas verificações
        </h2>
      </div>
      {checks.length === 0 ? (
        <p className={styles.empty}>Nenhuma verificação ainda.</p>
      ) : (
        <div className={pageStyles.tableWrap}>
          <table className={pageStyles.table}>
            <thead>
              <tr>
                <th scope="col">Endpoint</th>
                <th scope="col">Horário</th>
                <th scope="col">Resultado</th>
                <th scope="col">Código</th>
                <th scope="col">Resposta</th>
              </tr>
            </thead>
            <tbody>
              {checks.map((check) => (
                <tr key={check.id}>
                  <td>
                    <Link to={`/endpoints/${check.endpointId}`}>{check.endpointName}</Link>
                  </td>
                  <td>{formatDateTime(check.startedAtUtc)}</td>
                  <td>
                    <span title={check.failureMessage ?? undefined}>
                      <Badge tone={check.isSuccess ? 'success' : 'danger'}>
                        {check.isSuccess ? 'Sucesso' : 'Falha'}
                      </Badge>
                    </span>
                  </td>
                  <td>{check.statusCode ?? '—'}</td>
                  <td>{check.responseTimeMs === null ? '—' : `${check.responseTimeMs} ms`}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
