import { EmptyState } from '../../../components/ui/EmptyState';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import { useEndpoints } from '../../endpoints/hooks/useEndpoints';
import { MuteEndpointButton } from '../components/MuteEndpointButton';
import { useNotificationPreferences, useUpdatePreferences } from '../hooks/useNotifications';

export function NotificationPreferencesPage() {
  const preferences = useNotificationPreferences();
  const update = useUpdatePreferences();
  const endpoints = useEndpoints({ page: 1, pageSize: 100 });

  return (
    <section className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <p className={pageStyles.eyebrow}>Conta</p>
          <h1 className={pageStyles.title}>Notificações</h1>
          <p className={pageStyles.subtitle}>
            Escolha se quer receber no WhatsApp o aviso de abertura e de resolução dos incidentes.
          </p>
        </div>
      </div>

      {preferences.isPending ? (
        <p className={pageStyles.loading}>Carregando preferências...</p>
      ) : preferences.error ? (
        <div className={pageStyles.errorBox} role="alert">
          <p>{getErrorMessage(preferences.error)}</p>
          <button type="button" onClick={() => void preferences.refetch()}>
            Tentar novamente
          </button>
        </div>
      ) : (
        <>
          <div className={pageStyles.card}>
            <div className={pageStyles.cardBody}>
              <label>
                <input
                  type="checkbox"
                  checked={preferences.data.incidentAlertsEnabled}
                  disabled={update.isPending}
                  onChange={(event) => update.mutate(event.target.checked)}
                />{' '}
                Receber avisos de incidentes
              </label>
              {update.error ? <p role="alert">{getErrorMessage(update.error)}</p> : null}
            </div>
          </div>

          <div className={pageStyles.card}>
            <div className={pageStyles.cardBody}>
              <h2>Endpoints</h2>
              <p className={pageStyles.subtitle}>Silencie os avisos de endpoints específicos.</p>
            </div>
            {endpoints.data && endpoints.data.items.length === 0 ? (
              <EmptyState title="Nenhum endpoint" description="Cadastre um endpoint para poder silenciá-lo." />
            ) : (
              <div className={pageStyles.tableWrap}>
                <table className={pageStyles.table}>
                  <thead>
                    <tr>
                      <th>Endpoint</th>
                      <th>Avisos</th>
                      <th />
                    </tr>
                  </thead>
                  <tbody>
                    {(endpoints.data?.items ?? []).map((endpoint) => (
                      <tr key={endpoint.id}>
                        <td className={pageStyles.cellStrong}>{endpoint.name}</td>
                        <td>
                          {preferences.data.mutedEndpointIds.includes(endpoint.id)
                            ? 'Silenciados'
                            : 'Ativos'}
                        </td>
                        <td>
                          <MuteEndpointButton endpointId={endpoint.id} compact />
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}
    </section>
  );
}
