import { Button } from '../../../components/ui/Button';
import { Modal } from '../../../components/ui/Modal';
import styles from './DeleteEndpointModal.module.css';

interface DeleteEndpointModalProps {
  open: boolean;
  endpointName: string;
  isDeleting: boolean;
  onCancel: () => void;
  onConfirm: () => void;
}

export function DeleteEndpointModal({
  open,
  endpointName,
  isDeleting,
  onCancel,
  onConfirm
}: DeleteEndpointModalProps) {
  return (
    <Modal
      open={open}
      title="Excluir endpoint"
      onClose={onCancel}
      footer={
        <>
          <Button variant="secondary" onClick={onCancel} disabled={isDeleting}>
            Cancelar
          </Button>
          <Button variant="danger" onClick={onConfirm} isLoading={isDeleting}>
            Confirmar exclusão
          </Button>
        </>
      }
    >
      <div className={styles.content}>
        <p>
          Tem certeza que deseja excluir <strong>{endpointName}</strong>?
        </p>
        <p className={styles.warning}>
          O endpoint deixará de aparecer nas listas, filtros e contagens e não será mais
          monitorado. O histórico futuro é preservado.
        </p>
      </div>
    </Modal>
  );
}
