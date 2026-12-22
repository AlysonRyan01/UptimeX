import { z } from 'zod';
import { HTTP_METHODS } from '../api/endpointsApi';

const MAX_NAME_LENGTH = 100;
const MAX_URL_LENGTH = 2048;
const MIN_INTERVAL_SECONDS = 30;
const MAX_INTERVAL_SECONDS = 86400;
const MIN_TIMEOUT_SECONDS = 1;
const MAX_TIMEOUT_SECONDS = 120;
const MIN_STATUS_CODE = 100;
const MAX_STATUS_CODE = 599;
const MAX_EXPECTED_STATUS_CODES = 500;

function isValidHttpUrl(value: string): boolean {
  if (value.length === 0 || /\s/.test(value)) {
    return false;
  }

  try {
    const url = new URL(value);
    return (url.protocol === 'http:' || url.protocol === 'https:') && url.hostname.length > 0;
  } catch {
    return false;
  }
}

export function parseStatusCodes(text: string): number[] {
  const tokens = text
    .split(',')
    .map((token) => token.trim())
    .filter((token) => token.length > 0);

  return tokens.map((token) => (token === '' ? Number.NaN : Number(token)));
}

export const endpointFormSchema = z
  .object({
    name: z
      .string()
      .trim()
      .min(1, 'O nome do endpoint é obrigatório.')
      .max(MAX_NAME_LENGTH, 'O nome do endpoint deve ter no máximo 100 caracteres.'),
    url: z
      .string()
      .trim()
      .min(1, 'A URL é obrigatória.')
      .max(MAX_URL_LENGTH, 'A URL deve ter no máximo 2048 caracteres.')
      .refine(isValidHttpUrl, 'A URL deve ser um endereço HTTP ou HTTPS absoluto válido.'),
    method: z.enum(HTTP_METHODS, {
      errorMap: () => ({ message: 'O método HTTP informado é inválido.' })
    }),
    intervalSeconds: z
      .number({ invalid_type_error: 'O intervalo de monitoramento é obrigatório.' })
      .int('O intervalo deve ser um número inteiro de segundos.')
      .min(MIN_INTERVAL_SECONDS, 'O intervalo deve ser de no mínimo 30 segundos.')
      .max(MAX_INTERVAL_SECONDS, 'O intervalo deve ser de no máximo 86400 segundos.'),
    timeoutSeconds: z
      .number({ invalid_type_error: 'O timeout é obrigatório.' })
      .int('O timeout deve ser um número inteiro de segundos.')
      .min(MIN_TIMEOUT_SECONDS, 'O timeout deve ser de no mínimo 1 segundo.')
      .max(MAX_TIMEOUT_SECONDS, 'O timeout deve ser de no máximo 120 segundos.'),
    expectedStatusCodes: z
      .string()
      .trim()
      .min(1, 'Informe ao menos um código HTTP esperado.')
      .superRefine((value, context) => {
        const codes = parseStatusCodes(value);
        if (codes.length === 0) {
          context.addIssue({
            code: z.ZodIssueCode.custom,
            message: 'Informe ao menos um código HTTP esperado.'
          });
          return;
        }

        if (codes.length > MAX_EXPECTED_STATUS_CODES) {
          context.addIssue({
            code: z.ZodIssueCode.custom,
            message: 'Informe no máximo 500 códigos HTTP esperados.'
          });
          return;
        }

        if (
          codes.some(
            (code) =>
              !Number.isInteger(code) || code < MIN_STATUS_CODE || code > MAX_STATUS_CODE
          )
        ) {
          context.addIssue({
            code: z.ZodIssueCode.custom,
            message: 'Os códigos HTTP esperados devem estar entre 100 e 599.'
          });
          return;
        }

        if (new Set(codes).size !== codes.length) {
          context.addIssue({
            code: z.ZodIssueCode.custom,
            message: 'Os códigos HTTP esperados não podem se repetir.'
          });
        }
      }),
    isActive: z.boolean(),
    groupId: z.string().nullable()
  })
  .superRefine((values, context) => {
    if (values.timeoutSeconds > values.intervalSeconds) {
      context.addIssue({
        code: z.ZodIssueCode.custom,
        path: ['timeoutSeconds'],
        message: 'O timeout não pode ser maior que o intervalo de monitoramento.'
      });
    }
  });

export type EndpointFormValues = z.infer<typeof endpointFormSchema>;
