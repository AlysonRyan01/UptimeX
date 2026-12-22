import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { useToast } from '../../../components/ui/Toast';
import { getErrorMessage } from '../../../lib/http/errors';
import type { EndpointDto } from '../api/endpointsApi';
import {
  useDeleteEndpoint,
  useSetEndpointStatus
} from '../hooks/useEndpoints';
import { DeleteEndpointModal } from './DeleteEndpointModal';
import styles from './EndpointActions.module.css';

interface EndpointActionsProps {
  endpoint: EndpointDto;
}

export function EndpointActions({ endpoint }: EndpointActionsProps) {
  const navigate = useNavigate();
  const { showToast } = useToast();
  const statusMutation = useSetEndpointStatus();
  const deleteMutation = useDeleteEndpoint();
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);

  const handleToggleStatus = async () => {
    try {
      await statusMutation.mutateAsync({
        id: endpoint.id,
        isActive: !endpoint.isActive
      });
      showToast(
        endpoint.isActive
          ? 'Monitoramento desativado com sucesso.'
          : 'Monitoramento ativado com sucesso.'
      );
    } catch (error) {
      showToast(getErrorMessage(error), 'error');
    }
  };

  const handleDelete = async () => {
    try {
      await deleteMutation.mutateAsync(endpoint.id);
      setIsDeleteOpen(false);
      showToast('Endpoint excluído com sucesso.');
      navigate('/endpoints');
    } catch (error) {
      showToast(getErrorMessage(error), 'error');
    }
  };

  return (
    <div className={styles.actions}>
      <Link to={`/endpoints/${endpoint.id}/edit`} className={styles.editLink}>
        Editar
      </Link>
      <Button
        variant="secondary"
        onClick={() => void handleToggleStatus()}
        isLoading={statusMutation.isPending}
      >
        {endpoint.isActive ? 'Desativar' : 'Ativar'}
      </Button>
      <Button variant="danger" onClick={() => setIsDeleteOpen(true)}>
        Excluir
      </Button>

      <DeleteEndpointModal
        open={isDeleteOpen}
        endpointName={endpoint.name}
        isDeleting={deleteMutation.isPending}
        onCancel={() => setIsDeleteOpen(false)}
        onConfirm={() => void handleDelete()}
      />
    </div>
  );
}
