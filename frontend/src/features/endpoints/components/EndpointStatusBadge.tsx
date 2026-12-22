import { Badge } from '../../../components/ui/Badge';
import type { EndpointHealthState } from '../api/endpointsApi';

const LABELS: Record<EndpointHealthState, string> = {
  Online: 'Online',
  Offline: 'Offline',
  Waiting: 'Aguardando',
  Paused: 'Pausado'
};

const TONES: Record<EndpointHealthState, 'success' | 'danger' | 'info' | 'neutral'> = {
  Online: 'success',
  Offline: 'danger',
  Waiting: 'info',
  Paused: 'neutral'
};

export function endpointStateLabel(state: EndpointHealthState): string {
  return LABELS[state];
}

export function EndpointStatusBadge({ state }: { state: EndpointHealthState }) {
  return <Badge tone={TONES[state]}>{LABELS[state]}</Badge>;
}
