import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { TextField } from '../../../components/ui/TextField';
import { useToast } from '../../../components/ui/Toast';
import { getErrorMessage } from '../../../lib/http/errors';
import { ApiError } from '../../../lib/http/problemDetails';
import { authApi } from '../api/authApi';
import { resetPasswordSchema, type ResetPasswordFormValues } from '../schemas/authSchemas';
import styles from './AuthPage.module.css';

function readTokenFromHash(hash: string): string | null {
  const fragment = (hash || window.location.hash).replace(/^#/, '');
  const token = new URLSearchParams(fragment).get('token');
  return token && token.length > 0 ? token : null;
}

export function ResetPasswordPage() {
  const location = useLocation();
  const navigate = useNavigate();
  const { showToast } = useToast();
  // O token só existe em memória: lido do fragmento uma vez e removido da barra de endereço.
  const [token] = useState(() => readTokenFromHash(location.hash));
  const [tokenError, setTokenError] = useState<string | null>(null);
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting }
  } = useForm<ResetPasswordFormValues>({
    resolver: zodResolver(resetPasswordSchema),
    defaultValues: { newPassword: '', confirmPassword: '' }
  });

  useEffect(() => {
    if (window.location.hash.length > 0) {
      window.history.replaceState(window.history.state, '', window.location.pathname + window.location.search);
    }

    // Impede que o endereço (e o fragmento) vaze por Referer para outros sites.
    const meta = document.createElement('meta');
    meta.name = 'referrer';
    meta.content = 'no-referrer';
    document.head.appendChild(meta);
    return () => meta.remove();
  }, []);

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await authApi.resetPassword({ token: token ?? '', newPassword: values.newPassword });
      showToast('Senha alterada. Entre com a nova senha.');
      navigate('/entrar', { replace: true });
    } catch (caught) {
      if (caught instanceof ApiError) {
        const tokenMessages = caught.fieldErrors.token;
        if (tokenMessages && tokenMessages.length > 0) {
          setTokenError(tokenMessages[0]);
          return;
        }

        const passwordMessages = caught.fieldErrors.newPassword;
        if (passwordMessages && passwordMessages.length > 0) {
          setError('newPassword', { type: 'server', message: passwordMessages[0] });
          return;
        }
      }

      setServerError(getErrorMessage(caught));
    }
  });

  if (!token || tokenError) {
    return (
      <div className={styles.wrapper}>
        <div className={styles.card}>
          <h1 className={styles.title}>Redefinir senha</h1>
          <div className={styles.formError} role="alert">
            {tokenError ?? 'O link de redefinição é inválido ou expirou. Solicite um novo.'}
          </div>
          <div className={styles.footer}>
            <Link to="/recuperar-senha">Solicitar novo link</Link>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className={styles.wrapper}>
      <div className={styles.card}>
        <h1 className={styles.title}>Redefinir senha</h1>
        <p className={styles.subtitle}>Escolha uma nova senha para sua conta.</p>
        <form className={styles.form} onSubmit={onSubmit} noValidate>
          {serverError ? (
            <div className={styles.formError} role="alert">
              {serverError}
            </div>
          ) : null}
          <TextField
            label="Nova senha"
            type="password"
            autoComplete="new-password"
            hint="Mínimo de 10 caracteres."
            error={errors.newPassword?.message}
            {...register('newPassword')}
          />
          <TextField
            label="Confirmar nova senha"
            type="password"
            autoComplete="new-password"
            error={errors.confirmPassword?.message}
            {...register('confirmPassword')}
          />
          <Button type="submit" isLoading={isSubmitting}>
            Redefinir senha
          </Button>
        </form>
      </div>
    </div>
  );
}
