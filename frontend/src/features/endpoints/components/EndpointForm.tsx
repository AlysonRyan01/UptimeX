import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { Controller, useForm, type FieldPath } from 'react-hook-form';
import { Link } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { Select } from '../../../components/ui/Select';
import { TextField } from '../../../components/ui/TextField';
import { getErrorMessage } from '../../../lib/http/errors';
import { ApiError } from '../../../lib/http/problemDetails';
import { HTTP_METHODS, type EndpointHttpMethod } from '../api/endpointsApi';
import {
  endpointFormSchema,
  type EndpointFormValues
} from '../schemas/endpointSchema';
import { EndpointGroupField } from './EndpointGroupField';
import styles from './EndpointForm.module.css';

const FORM_FIELDS = new Set<FieldPath<EndpointFormValues>>([
  'name',
  'url',
  'method',
  'intervalSeconds',
  'timeoutSeconds',
  'expectedStatusCodes',
  'isActive',
  'groupId'
]);

export interface EndpointFormDefaults {
  name?: string;
  url?: string;
  method?: EndpointHttpMethod;
  intervalSeconds?: number;
  timeoutSeconds?: number;
  expectedStatusCodes?: string;
  isActive?: boolean;
  groupId?: string | null;
}

interface EndpointFormProps {
  mode: 'create' | 'edit';
  initialValues?: EndpointFormDefaults;
  onSubmit: (values: EndpointFormValues) => Promise<void>;
  isSubmitting: boolean;
  cancelTo: string;
}

export function EndpointForm({
  mode,
  initialValues,
  onSubmit,
  isSubmitting,
  cancelTo
}: EndpointFormProps) {
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    control,
    setError,
    formState: { errors }
  } = useForm<EndpointFormValues>({
    resolver: zodResolver(endpointFormSchema),
    defaultValues: {
      name: initialValues?.name ?? '',
      url: initialValues?.url ?? '',
      method: initialValues?.method ?? 'GET',
      intervalSeconds: initialValues?.intervalSeconds ?? 300,
      timeoutSeconds: initialValues?.timeoutSeconds ?? 30,
      expectedStatusCodes: initialValues?.expectedStatusCodes ?? '200',
      isActive: initialValues?.isActive ?? true,
      groupId: initialValues?.groupId ?? null
    }
  });

  const submitHandler = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await onSubmit(values);
    } catch (caught) {
      if (caught instanceof ApiError) {
        let hasFieldErrors = false;
        for (const [field, messages] of Object.entries(caught.fieldErrors)) {
          if (messages.length === 0) {
            continue;
          }

          const formField = field as FieldPath<EndpointFormValues>;
          if (FORM_FIELDS.has(formField)) {
            setError(formField, { type: 'server', message: messages[0] });
            hasFieldErrors = true;
          }
        }

        if (!hasFieldErrors) {
          setServerError(caught.detail);
        }
      } else {
        setServerError(getErrorMessage(caught));
      }
    }
  });

  return (
    <form className={styles.form} onSubmit={submitHandler} noValidate>
      {serverError ? (
        <div className={styles.formError} role="alert">
          {serverError}
        </div>
      ) : null}

      <div className={styles.grid}>
        <TextField
          label="Nome"
          placeholder="Ex.: Health Check da API"
          error={errors.name?.message}
          {...register('name')}
        />
        <TextField
          label="URL"
          type="url"
          placeholder="https://api.exemplo.com/health"
          error={errors.url?.message}
          {...register('url')}
        />
        <Select
          label="Método HTTP"
          error={errors.method?.message}
          {...register('method')}
        >
          {HTTP_METHODS.map((method) => (
            <option key={method} value={method}>
              {method}
            </option>
          ))}
        </Select>
        <Controller
          control={control}
          name="groupId"
          render={({ field }) => (
            <EndpointGroupField
              value={field.value ?? ''}
              onChange={(value) => field.onChange(value === '' ? null : value)}
              error={errors.groupId?.message}
            />
          )}
        />
        <TextField
          label="Intervalo (segundos)"
          type="number"
          min={30}
          max={86400}
          hint="Entre 30 e 86400 segundos. Padrão: 300 (5 minutos)."
          error={errors.intervalSeconds?.message}
          {...register('intervalSeconds', { valueAsNumber: true })}
        />
        <TextField
          label="Timeout (segundos)"
          type="number"
          min={1}
          max={120}
          hint="Entre 1 e 120 segundos e menor ou igual ao intervalo. Padrão: 30."
          error={errors.timeoutSeconds?.message}
          {...register('timeoutSeconds', { valueAsNumber: true })}
        />
        <TextField
          label="Códigos HTTP esperados"
          placeholder="200, 204"
          hint="Separe múltiplos códigos por vírgula. Padrão: 200."
          error={errors.expectedStatusCodes?.message}
          {...register('expectedStatusCodes')}
        />
        {mode === 'create' ? (
          <label className={styles.checkbox}>
            <input type="checkbox" {...register('isActive')} />
            <span>Monitoramento ativo</span>
          </label>
        ) : null}
      </div>

      <div className={styles.footer}>
        <Button type="submit" isLoading={isSubmitting}>
          Salvar endpoint
        </Button>
        <Link to={cancelTo} className={styles.cancelLink}>
          Cancelar
        </Link>
      </div>
    </form>
  );
}
