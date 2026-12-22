import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useState } from 'react';
import { useForm, type FieldPath } from 'react-hook-form';
import { Button } from '../../../components/ui/Button';
import { Modal } from '../../../components/ui/Modal';
import { TextField } from '../../../components/ui/TextField';
import { getErrorMessage } from '../../../lib/http/errors';
import { ApiError } from '../../../lib/http/problemDetails';
import type { GroupDto } from '../api/groupsApi';
import { groupFormSchema, type GroupFormValues } from '../schemas/groupSchema';

interface GroupFormModalProps {
  open: boolean;
  mode: 'create' | 'edit';
  group?: GroupDto | null;
  isSubmitting: boolean;
  onClose: () => void;
  onSubmit: (values: GroupFormValues) => Promise<void>;
}

const GROUP_FIELDS = new Set<FieldPath<GroupFormValues>>(['name', 'description']);

export function GroupFormModal({
  open,
  mode,
  group,
  isSubmitting,
  onClose,
  onSubmit
}: GroupFormModalProps) {
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors }
  } = useForm<GroupFormValues>({
    resolver: zodResolver(groupFormSchema),
    defaultValues: {
      name: group?.name ?? '',
      description: group?.description ?? ''
    }
  });

  useEffect(() => {
    if (open) {
      setServerError(null);
      reset({
        name: group?.name ?? '',
        description: group?.description ?? ''
      });
    }
  }, [open, group, reset]);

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

          const formField = field as FieldPath<GroupFormValues>;
          if (GROUP_FIELDS.has(formField)) {
            setError(formField, { type: 'server', message: messages[0] });
            hasFieldErrors = true;
          }
        }

        if (!hasFieldErrors) {
          setServerError(
            caught.code === 'group_name_conflict'
              ? 'Já existe um grupo com este nome.'
              : caught.detail
          );
        }
      } else {
        setServerError(getErrorMessage(caught));
      }
    }
  });

  return (
    <Modal
      open={open}
      title={mode === 'create' ? 'Novo grupo' : 'Renomear grupo'}
      onClose={onClose}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            Cancelar
          </Button>
          <Button
            type="submit"
            form="group-form"
            isLoading={isSubmitting}
          >
            Salvar grupo
          </Button>
        </>
      }
    >
      <form id="group-form" onSubmit={submitHandler} noValidate>
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          {serverError ? (
            <div
              role="alert"
              style={{
                padding: '12px 14px',
                borderRadius: 10,
                background: 'var(--color-danger-soft)',
                color: 'var(--color-danger)',
                fontSize: 14,
                fontWeight: 500
              }}
            >
              {serverError}
            </div>
          ) : null}
          <TextField
            label="Nome"
            placeholder="Ex.: Produção"
            error={errors.name?.message}
            {...register('name')}
          />
          <TextField
            label="Descrição"
            placeholder="Opcional"
            error={errors.description?.message}
            {...register('description')}
          />
        </div>
      </form>
    </Modal>
  );
}
