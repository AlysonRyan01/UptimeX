import { useState } from 'react';
import { Badge } from '../../../components/ui/Badge';
import { Button } from '../../../components/ui/Button';
import { EmptyState } from '../../../components/ui/EmptyState';
import { Select } from '../../../components/ui/Select';
import { TextField } from '../../../components/ui/TextField';
import { formatDateTime } from '../../../lib/format/dateTime';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import type { CheckListParams } from '../api/endpointsApi';
import { useEndpointChecks } from '../hooks/useEndpointChecks';
import styles from './CheckHistory.module.css';

const PAGE_SIZE = 20;

function toIso(localValue: string): string | undefined {
  if (!localValue) {
    return undefined;
  }

  const date = new Date(localValue);
  return Number.isNaN(date.getTime()) ? undefined : date.toISOString();
}

interface CheckHistoryProps {
  endpointId: string;
  fastRefresh?: boolean;
}

export function CheckHistory({ endpointId, fastRefresh = false }: CheckHistoryProps) {
  const [page, setPage] = useState(1);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [result, setResult] = useState('');
  const [statusCode, setStatusCode] = useState('');

  const parsedCode = Number.parseInt(statusCode, 10);
  const params: CheckListParams = {
    page,
    pageSize: PAGE_SIZE,
    from: toIso(from),
    to: toIso(to),
    result: result === 'success' || result === 'failure' ? result : undefined,
    statusCode: Number.isNaN(parsedCode) ? undefined : parsedCode
  };

  const query = useEndpointChecks(endpointId, params, fastRefresh);
  const data = query.data;
  const hasFilters = from !== '' || to !== '' || result !== '' || statusCode !== '';
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / PAGE_SIZE)) : 1;

  const change = (setter: (value: string) => void) => (value: string) => {
    setter(value);
    setPage(1);
  };

  return (
    <div className={pageStyles.card}>
      <div className={pageStyles.cardBody}>
        <h2 className={styles.title}>Histórico de verificações</h2>
      </div>

      <div className={styles.filters}>
        <TextField
          label="De"
          type="datetime-local"
          value={from}
          onChange={(event) => change(setFrom)(event.target.value)}
        />
        <TextField
          label="Até"
          type="datetime-local"
          value={to}
          onChange={(event) => change(setTo)(event.target.value)}
        />
        <Select
          label="Resultado"
          value={result}
          onChange={(event) => change(setResult)(event.target.value)}
        >
          <option value="">Todos</option>
          <option value="success">Sucesso</option>
          <option value="failure">Falha</option>
        </Select>
        <TextField
          label="Código HTTP"
          inputMode="numeric"
          placeholder="Ex.: 500"
          value={statusCode}
          onChange={(event) => change(setStatusCode)(event.target.value.replace(/\D/g, ''))}
        />
      </div>

      {query.isPending ? (
        <p className={pageStyles.loading} role="status">
          Carregando histórico...
        </p>
      ) : query.isError ? (
        <div className={pageStyles.cardBody}>
          <div className={pageStyles.errorBox} role="alert">
            <span>{getErrorMessage(query.error)}</span>
            <Button variant="secondary" onClick={() => void query.refetch()}>
              Tentar novamente
            </Button>
          </div>
        </div>
      ) : !data || data.totalCount === 0 ? (
        <EmptyState
          title={hasFilters ? 'Nenhuma verificação encontrada' : 'Nenhuma verificação ainda'}
          description={
            hasFilters
              ? 'Ajuste o período ou os filtros para ver outros resultados.'
              : 'A primeira verificação acontece em instantes após o endpoint ser ativado.'
          }
        />
      ) : (
        <>
          <dl className={styles.summary} aria-label="Resumo do filtro">
            <div>
              <dt>Total</dt>
              <dd>{data.summary.total}</dd>
            </div>
            <div>
              <dt>Sucessos</dt>
              <dd>{data.summary.successes}</dd>
            </div>
            <div>
              <dt>Falhas</dt>
              <dd>{data.summary.failures}</dd>
            </div>
            <div>
              <dt>Taxa de sucesso</dt>
              <dd>
                {data.summary.successRate === null ? '—' : `${data.summary.successRate.toFixed(1)}%`}
              </dd>
            </div>
            <div>
              <dt>Tempo médio</dt>
              <dd>
                {data.summary.averageResponseTimeMs === null
                  ? '—'
                  : `${Math.round(data.summary.averageResponseTimeMs)} ms`}
              </dd>
            </div>
          </dl>

          <div className={pageStyles.tableWrap}>
            <table className={pageStyles.table}>
              <thead>
                <tr>
                  <th>Data/hora</th>
                  <th>Resultado</th>
                  <th>Código</th>
                  <th>Tempo</th>
                  <th>Origem</th>
                  <th>Detalhe</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((item) => (
                  <tr key={item.id}>
                    <td>{formatDateTime(item.startedAt)}</td>
                    <td>
                      <Badge tone={item.isSuccess ? 'success' : 'danger'}>
                        {item.isSuccess ? 'Sucesso' : 'Falha'}
                      </Badge>
                    </td>
                    <td>{item.statusCode ?? '—'}</td>
                    <td>{item.responseTimeMs === null ? '—' : `${item.responseTimeMs} ms`}</td>
                    <td>{item.origin === 'Manual' ? 'Manual' : 'Automática'}</td>
                    <td className={pageStyles.cellMuted}>{item.failureMessage ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className={pageStyles.pagination}>
            <span className={pageStyles.paginationInfo}>
              {data.totalCount} {data.totalCount === 1 ? 'verificação' : 'verificações'}
            </span>
            {totalPages > 1 ? (
              <nav className={pageStyles.paginationControls} aria-label="Paginação do histórico">
                <Button
                  variant="secondary"
                  disabled={page <= 1}
                  onClick={() => setPage((current) => Math.max(1, current - 1))}
                >
                  Anterior
                </Button>
                <span className={pageStyles.pageIndicator}>
                  Página {data.page} de {totalPages}
                </span>
                <Button
                  variant="secondary"
                  disabled={page >= totalPages}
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
  );
}
