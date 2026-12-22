import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, useNavigate } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { TextField } from '../../../components/ui/TextField';
import { getErrorMessage } from '../../../lib/http/errors';
import { ApiError } from '../../../lib/http/problemDetails';
import { authApi } from '../api/authApi';
import { useAuth } from '../AuthProvider';
import { registerSchema, type RegisterFormValues } from '../schemas/authSchemas';
import styles from './AuthPage.module.css';

export function RegisterPage() {
  const { signIn } = useAuth();
  const navigate = useNavigate();
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting }
  } = useForm<RegisterFormValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: { name: '', email: '', whatsAppNumber: '', password: '', organizationName: '' }
  });

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      const result = await authApi.register({
        ...values,
        organizationName: values.organizationName || undefined
      });
      signIn(result);
      navigate('/endpoints', { replace: true });
    } catch (caught) {
      if (caught instanceof ApiError) {
        if (caught.code === 'email_already_registered') {
          setError('email', { type: 'server', message: caught.detail });
          return;
        }

        const fields = Object.entries(caught.fieldErrors);
        if (fields.length > 0) {
          for (const [field, messages] of fields) {
            if (field in values && messages.length > 0) {
              setError(field as keyof RegisterFormValues, { type: 'server', message: messages[0] });
            }
          }
          return;
        }
      }

      setServerError(getErrorMessage(caught));
    }
  });

  return (
    <div className={styles.wrapper}>
      <div className={styles.card}>
        <h1 className={styles.title}>Criar conta</h1>
        <p className={styles.subtitle}>
          Cadastre-se para monitorar seus endpoints. O WhatsApp é usado para a recuperação de senha.
        </p>
        <form className={styles.form} onSubmit={onSubmit} noValidate>
          {serverError ? (
            <div className={styles.formError} role="alert">
              {serverError}
            </div>
          ) : null}
          <TextField label="Nome" autoComplete="name" error={errors.name?.message} {...register('name')} />
          <TextField
            label="E-mail"
            type="email"
            autoComplete="username"
            error={errors.email?.message}
            {...register('email')}
          />
          <TextField
            label="WhatsApp"
            type="tel"
            autoComplete="tel"
            placeholder="+55 11 91234-5678"
            hint="Com código do país, de 8 a 15 dígitos."
            error={errors.whatsAppNumber?.message}
            {...register('whatsAppNumber')}
          />
          <TextField
            label="Senha"
            type="password"
            autoComplete="new-password"
            hint="Mínimo de 10 caracteres."
            error={errors.password?.message}
            {...register('password')}
          />
          <TextField
            label="Nome da organização (opcional)"
            error={errors.organizationName?.message}
            {...register('organizationName')}
          />
          <Button type="submit" isLoading={isSubmitting}>
            Criar conta
          </Button>
        </form>
        <div className={styles.footer}>
          <span>
            Já tem conta? <Link to="/entrar">Entrar</Link>
          </span>
        </div>
      </div>
    </div>
  );
}
