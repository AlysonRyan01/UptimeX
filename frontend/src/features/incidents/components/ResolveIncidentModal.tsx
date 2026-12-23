import { Modal } from '../../../components/ui/Modal';
import type { IncidentDto } from '../api/incidentsApi';
import { useResolveIncident, useUpdateIncidentDescription } from '../hooks/useIncidents';
import { IncidentDescriptionForm } from './IncidentDescriptionForm';

interface IncidentModalProps {
  open: boolean;
  incident: IncidentDto;
  onClose: () => void;
}

export function ResolveIncidentModal({ open, incident, onClose }: IncidentModalProps) {
  const mutation = useResolveIncident();

  return (
    <Modal open={open} title="Resolver incidente" onClose={onClose}>
      <p>
        Informe o que aconteceu em <strong>{incident.endpointName}</strong>. A descrição é
        obrigatória para resolver manualmente.
      </p>
      <IncidentDescriptionForm
        initialValue={incident.description}
        submitLabel="Resolver incidente"
        onCancel={onClose}
        onSubmit={async (description) => {
          await mutation.mutateAsync({ id: incident.id, description });
          onClose();
        }}
      />
    </Modal>
  );
}

export function EditIncidentDescriptionModal({ open, incident, onClose }: IncidentModalProps) {
  const mutation = useUpdateIncidentDescription();

  return (
    <Modal
      open={open}
      title={incident.description ? 'Editar descrição' : 'Adicionar descrição'}
      onClose={onClose}
    >
      <IncidentDescriptionForm
        initialValue={incident.description}
        submitLabel="Salvar descrição"
        onCancel={onClose}
        onSubmit={async (description) => {
          await mutation.mutateAsync({ id: incident.id, description });
          onClose();
        }}
      />
    </Modal>
  );
}
