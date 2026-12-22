import { z } from 'zod';

const MAX_NAME_LENGTH = 100;
const MAX_EMAIL_LENGTH = 254;
const MIN_PASSWORD_LENGTH = 10;
const MAX_PASSWORD_LENGTH = 128;

export function normalizeWhatsApp(value: string): string {
  return value.replace(/[\s+\-()]/g, '');
}

const emailField = z
  .string()
  .trim()
  .min(1, 'Informe o e-mail.')
  .max(MAX_EMAIL_LENGTH, 'O e-mail deve ter no máximo 254 caracteres.')
  .regex(/^[^@\s]+@[^@\s]+\.[^@\s]+$/, 'Informe um e-mail válido.');

export const passwordField = z
  .string()
  .min(MIN_PASSWORD_LENGTH, 'A senha deve ter no mínimo 10 caracteres.')
  .max(MAX_PASSWORD_LENGTH, 'A senha deve ter no máximo 128 caracteres.')
  .refine((value) => value.trim().length > 0, 'A senha não pode conter apenas espaços.');

export const loginSchema = z.object({
  email: z.string().trim().min(1, 'Informe o e-mail.'),
  password: z.string().min(1, 'Informe a senha.')
});

export const registerSchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, 'O nome é obrigatório.')
    .max(MAX_NAME_LENGTH, 'O nome deve ter no máximo 100 caracteres.'),
  email: emailField,
  whatsAppNumber: z
    .string()
    .trim()
    .refine(
      (value) => /^\d{8,15}$/.test(normalizeWhatsApp(value)),
      'Informe o WhatsApp com código do país e de 8 a 15 dígitos.'
    ),
  password: passwordField,
  organizationName: z
    .string()
    .trim()
    .max(MAX_NAME_LENGTH, 'O nome da organização deve ter no máximo 100 caracteres.')
    .optional()
});

export type LoginFormValues = z.infer<typeof loginSchema>;
export type RegisterFormValues = z.infer<typeof registerSchema>;

export const forgotPasswordSchema = z.object({
  email: emailField
});

export const resetPasswordSchema = z
  .object({
    newPassword: passwordField,
    confirmPassword: z.string().min(1, 'Confirme a nova senha.')
  })
  .refine((values) => values.newPassword === values.confirmPassword, {
    path: ['confirmPassword'],
    message: 'As senhas não conferem.'
  });

export type ForgotPasswordFormValues = z.infer<typeof forgotPasswordSchema>;
export type ResetPasswordFormValues = z.infer<typeof resetPasswordSchema>;
