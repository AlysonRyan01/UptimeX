import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link } from 'react-router-dom';
import { Button } from '../../../components/ui/Button';
import { TextField } from '../../../components/ui/TextField';
import { getErrorMessage } from '../../../lib/http/errors';
import { authApi } from '../api/authApi';
import { forgotPasswordSchema, type ForgotPasswordFormValues } from '../schemas/authSchemas';
import styles from './AuthPage.module.css';

export function ForgotPasswordPage() {
  const [submitted, setSubmitted] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting }
  } = useForm<ForgotPasswordFormValues>({
    resolver: zodResolver(forgotPasswordSchema),
    defaultValues: { email: '' }
  });

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await authApi.forgotPassword(values);
      // A confirmação é sempre a mesma, exista ou não a conta.
      setSubmitted(true);
    } catch (caught) {
      setServerError(getErrorMessage(caught));
    }
  });

  return (
    <div className={styles.wrapper}>
      <div className={styles.card}>
        <h1 className={styles.title}>Recuperar senha</h1>
        {submitted ? (
          <>
            <p className={styles.subtitle} role="status">
              Se o e-mail estiver cadastrado, enviaremos um link de redefinição para o WhatsApp da
              conta. O link vale por tempo limitado e só pode ser usado uma vez.
            </p>
            <div className={styles.footer}>
              <Link to="/entrar">Voltar para o login</Link>
            </div>
          </>
        ) : (
          <>
            <p className={styles.subtitle}>
              Informe o e-mail da sua conta. O link de redefinição é enviado por WhatsApp.
            </p>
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
              <Button type="submit" isLoading={isSubmitting}>
                Enviar link
              </Button>
            </form>
            <div className={styles.footer}>
              <Link to="/entrar">Voltar para o login</Link>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
