import { Button } from '../../../components/ui/Button';
import { useToast } from '../../../components/ui/Toast';
import { getErrorMessage } from '../../../lib/http/errors';
import { ApiError } from '../../../lib/http/problemDetails';
import { useRunCheck } from '../hooks/useEndpointChecks';

interface RunCheckButtonProps {
  endpointId: string;
  disabled?: boolean;
  onAccepted?: () => void;
}

function describeError(error: unknown): string {
  if (error instanceof ApiError && error.status === 429) {
    return 'Limite de verificações manuais atingido. Aguarde um instante e tente novamente.';
  }

  return getErrorMessage(error);
}

export function RunCheckButton({ endpointId, disabled, onAccepted }: RunCheckButtonProps) {
  const { showToast } = useToast();
  const mutation = useRunCheck(endpointId);

  const handleClick = async () => {
    try {
      await mutation.mutateAsync();
      showToast('Verificação solicitada. O resultado aparecerá em instantes.');
      onAccepted?.();
    } catch (error) {
      showToast(describeError(error), 'error');
    }
  };

  return (
    <Button
      variant="secondary"
      onClick={() => void handleClick()}
      isLoading={mutation.isPending}
      disabled={disabled}
      title={disabled ? 'Reative o endpoint para verificar agora' : undefined}
    >
      Verificar agora
    </Button>
  );
}
