import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Button } from '../../../components/ui/Button';
import { getErrorMessage } from '../../../lib/http/errors';
import {
  INCIDENT_DESCRIPTION_MAX,
  incidentDescriptionSchema,
  type IncidentDescriptionValues
} from '../schemas/incidentSchema';

interface IncidentDescriptionFormProps {
  initialValue?: string | null;
  submitLabel: string;
  onSubmit: (description: string) => Promise<unknown>;
  onCancel: () => void;
}

export function IncidentDescriptionForm({
  initialValue,
  submitLabel,
  onSubmit,
  onCancel
}: IncidentDescriptionFormProps) {
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting }
  } = useForm<IncidentDescriptionValues>({
    resolver: zodResolver(incidentDescriptionSchema),
    defaultValues: { description: initialValue ?? '' }
  });

  const submit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await onSubmit(values.description);
    } catch (caught) {
      setServerError(getErrorMessage(caught));
    }
  });

  return (
    <form onSubmit={(event) => void submit(event)} noValidate>
      <label htmlFor="incident-description">Descrição</label>
      <textarea
        id="incident-description"
        rows={4}
        aria-invalid={errors.description ? true : undefined}
        placeholder="Ex.: causa raiz, o que foi feito, próximos passos"
        {...register('description')}
      />
      <small>Até {INCIDENT_DESCRIPTION_MAX} caracteres, em texto simples.</small>
      {errors.description ? <p role="alert">{errors.description.message}</p> : null}
      {serverError ? <p role="alert">{serverError}</p> : null}
      <div>
        <Button type="button" variant="secondary" onClick={onCancel} disabled={isSubmitting}>
          Cancelar
        </Button>
        <Button type="submit" isLoading={isSubmitting}>
          {submitLabel}
        </Button>
      </div>
    </form>
  );
}
