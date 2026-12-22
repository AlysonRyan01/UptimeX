import { Link, useNavigate } from 'react-router-dom';
import { useToast } from '../../../components/ui/Toast';
import pageStyles from '../../../styles/page.module.css';
import { EndpointForm } from '../components/EndpointForm';
import { useCreateEndpoint } from '../hooks/useEndpoints';
import { parseStatusCodes } from '../schemas/endpointSchema';

export function EndpointFormPage() {
  const navigate = useNavigate();
  const { showToast } = useToast();
  const createMutation = useCreateEndpoint();

  return (
    <section className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <p className={pageStyles.eyebrow}>Endpoints</p>
          <h1 className={pageStyles.title}>Novo endpoint</h1>
          <p className={pageStyles.subtitle}>
            Informe a URL e a configuração de monitoramento. Os campos opcionais já vêm com
            os valores padrão recomendados.
          </p>
        </div>
        <div className={pageStyles.actions}>
          <Link to="/endpoints" className={pageStyles.secondaryLink}>
            Voltar para endpoints
          </Link>
        </div>
      </div>

      <div className={pageStyles.card}>
        <div className={pageStyles.cardBody}>
          <EndpointForm
            mode="create"
            cancelTo="/endpoints"
            isSubmitting={createMutation.isPending}
            initialValues={{
              method: 'GET',
              intervalSeconds: 300,
              timeoutSeconds: 30,
              expectedStatusCodes: '200',
              isActive: true,
              groupId: null
            }}
            onSubmit={async (values) => {
              const created = await createMutation.mutateAsync({
                name: values.name,
                url: values.url,
                method: values.method,
                intervalSeconds: values.intervalSeconds,
                timeoutSeconds: values.timeoutSeconds,
                expectedStatusCodes: parseStatusCodes(values.expectedStatusCodes),
                isActive: values.isActive,
                groupId: values.groupId
              });
              showToast('Endpoint criado com sucesso.');
              navigate(`/endpoints/${created.id}`);
            }}
          />
        </div>
      </div>
    </section>
  );
}
