import { useState } from 'react';
import { Button } from '../../../components/ui/Button';
import type { IncidentDto } from '../api/incidentsApi';
import { EditIncidentDescriptionModal, ResolveIncidentModal } from './ResolveIncidentModal';

export function IncidentActions({ incident }: { incident: IncidentDto }) {
  const [mode, setMode] = useState<'resolve' | 'description' | null>(null);
  const close = () => setMode(null);

  return (
    <>
      {incident.isOngoing ? (
        <Button variant="secondary" onClick={() => setMode('resolve')}>
          Resolver incidente
        </Button>
      ) : null}
      <Button variant="secondary" onClick={() => setMode('description')}>
        {incident.description ? 'Editar descrição' : 'Adicionar descrição'}
      </Button>
      {mode === 'resolve' ? <ResolveIncidentModal open incident={incident} onClose={close} /> : null}
      {mode === 'description' ? (
        <EditIncidentDescriptionModal open incident={incident} onClose={close} />
      ) : null}
    </>
  );
}
