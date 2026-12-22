import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { TextField } from '../../../components/ui/TextField';
import { getErrorMessage } from '../../../lib/http/errors';
import { authApi } from '../api/authApi';
import { useAuth } from '../AuthProvider';
import { loginSchema, type LoginFormValues } from '../schemas/authSchemas';
import styles from './AuthPage.module.css';

interface LocationState {
  from?: { pathname?: string; search?: string };
}

export function LoginPage() {
  const { signIn } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting }
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' }
  });

  const from = (location.state as LocationState | null)?.from;
  const destination = from?.pathname ? `${from.pathname}${from.search ?? ''}` : '/endpoints';

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      const result = await authApi.login(values);
      signIn(result);
      navigate(destination, { replace: true });
    } catch (caught) {
      setServerError(getErrorMessage(caught));
    }
  });

  return (
    <div className={styles.wrapper}>
      <div className={styles.card}>
        <h1 className={styles.title}>Entrar</h1>
        <p className={styles.subtitle}>Acesse sua conta para gerenciar seus endpoints.</p>
        <form className={styles.form} onSubmit={onSubmit} noValidate>
          {serverError ? (
            <div className={styles.formError} role="alert">
              {serverError}
            </div>
          ) : null}
          <TextField
            label="E-mail"
            type="email"
            autoComplete="username"
            error={errors.email?.message}
            {...register('email')}
          />
          <TextField
            label="Senha"
            type="password"
            autoComplete="current-password"
            error={errors.password?.message}
            {...register('password')}
          />
          <Button type="submit" isLoading={isSubmitting}>
            Entrar
          </Button>
        </form>
        <div className={styles.footer}>
          <Link to="/recuperar-senha">Esqueci minha senha</Link>
          <span>
            Ainda não tem conta? <Link to="/cadastro">Criar conta</Link>
          </span>
        </div>
      </div>
    </div>
  );
}
