import { Badge } from '../../../components/ui/Badge';
import type { IncidentStatus } from '../api/incidentsApi';

const LABELS: Record<IncidentStatus, string> = {
  Open: 'Em andamento',
  ResolvedAutomatically: 'Resolvido automaticamente',
  ResolvedManually: 'Resolvido manualmente',
  ClosedByReactivation: 'Encerrado por reativação',
  ClosedByDeletion: 'Encerrado por exclusão'
};

const TONES: Record<IncidentStatus, 'success' | 'danger' | 'info' | 'neutral'> = {
  Open: 'danger',
  ResolvedAutomatically: 'success',
  ResolvedManually: 'success',
  ClosedByReactivation: 'neutral',
  ClosedByDeletion: 'neutral'
};

export function IncidentStatusBadge({ status }: { status: IncidentStatus }) {
  return <Badge tone={TONES[status]}>{LABELS[status]}</Badge>;
}
