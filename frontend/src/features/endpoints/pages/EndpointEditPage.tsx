import { Link, useNavigate, useParams } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { EmptyState } from '../../../components/ui/EmptyState';
import { useToast } from '../../../components/ui/Toast';
import { getErrorMessage } from '../../../lib/http/errors';
import { ApiError } from '../../../lib/http/problemDetails';
import pageStyles from '../../../styles/page.module.css';
import { EndpointForm, type EndpointFormDefaults } from '../components/EndpointForm';
import { useEndpoint, useUpdateEndpoint } from '../hooks/useEndpoints';
import { parseStatusCodes } from '../schemas/endpointSchema';

export function EndpointEditPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { showToast } = useToast();
  const endpointQuery = useEndpoint(id);
  const updateMutation = useUpdateEndpoint();

  if (endpointQuery.isPending) {
    return (
      <section className={pageStyles.page}>
        <p className={pageStyles.loading} role="status">
          Carregando endpoint...
        </p>
      </section>
    );
  }

  const isNotFound =
    endpointQuery.error instanceof ApiError && endpointQuery.error.status === 404;

  if (endpointQuery.isError || !endpointQuery.data) {
    return (
      <section className={pageStyles.page}>
        <div className={pageStyles.card}>
          {isNotFound ? (
            <EmptyState
              title="Endpoint não encontrado"
              description="O endpoint solicitado não existe ou não está disponível para este workspace."
              action={
                <Link to="/endpoints" className={pageStyles.primaryLink}>
                  Voltar para endpoints
                </Link>
              }
            />
          ) : (
            <div className={pageStyles.cardBody}>
              <div className={pageStyles.errorBox} role="alert">
                <span>{getErrorMessage(endpointQuery.error)}</span>
                <Button variant="secondary" onClick={() => void endpointQuery.refetch()}>
                  Tentar novamente
                </Button>
              </div>
            </div>
          )}
        </div>
      </section>
    );
  }

  const endpoint = endpointQuery.data;
  const initialValues: EndpointFormDefaults = {
    name: endpoint.name,
    url: endpoint.url,
    method: endpoint.method,
    intervalSeconds: endpoint.intervalSeconds,
    timeoutSeconds: endpoint.timeoutSeconds,
    expectedStatusCodes: endpoint.expectedStatusCodes.join(', '),
    isActive: endpoint.isActive,
    groupId: endpoint.group?.id ?? null
  };

  return (
    <section className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <p className={pageStyles.eyebrow}>Endpoints</p>
          <h1 className={pageStyles.title}>Editar endpoint</h1>
          <p className={pageStyles.subtitle}>
            Atualize a configuração de <strong>{endpoint.name}</strong>.
          </p>
        </div>
        <div className={pageStyles.actions}>
          <Link to={`/endpoints/${endpoint.id}`} className={pageStyles.secondaryLink}>
            Voltar para detalhes
          </Link>
        </div>
      </div>

      <div className={pageStyles.card}>
        <div className={pageStyles.cardBody}>
          <EndpointForm
            mode="edit"
            cancelTo={`/endpoints/${endpoint.id}`}
            initialValues={initialValues}
            isSubmitting={updateMutation.isPending}
            onSubmit={async (values) => {
              await updateMutation.mutateAsync({
                id: endpoint.id,
                input: {
                  name: values.name,
                  url: values.url,
                  method: values.method,
                  intervalSeconds: values.intervalSeconds,
                  timeoutSeconds: values.timeoutSeconds,
                  expectedStatusCodes: parseStatusCodes(values.expectedStatusCodes),
                  groupId: values.groupId
                }
              });
              showToast('Endpoint atualizado com sucesso.');
              navigate(`/endpoints/${endpoint.id}`);
            }}
          />
        </div>
      </div>
    </section>
  );
}
