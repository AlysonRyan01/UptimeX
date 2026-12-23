import { Button } from '../../../components/ui/Button';
import { useNotificationPreferences, useSetEndpointMuted } from '../hooks/useNotifications';

interface MuteEndpointButtonProps {
  endpointId: string;
  /** Rótulos curtos (lista) ou completos (detalhes do endpoint). */
  compact?: boolean;
}

export function MuteEndpointButton({ endpointId, compact = false }: MuteEndpointButtonProps) {
  const preferences = useNotificationPreferences();
  const mutation = useSetEndpointMuted();

  if (!preferences.data) {
    return null;
  }

  const muted = preferences.data.mutedEndpointIds.includes(endpointId);
  const label = muted
    ? 'Reativar avisos'
    : compact
      ? 'Silenciar'
      : 'Silenciar avisos deste endpoint';

  return (
    <Button
      variant="secondary"
      disabled={mutation.isPending}
      aria-pressed={muted}
      onClick={() => mutation.mutate({ endpointId, muted: !muted })}
    >
      {label}
    </Button>
  );
}
