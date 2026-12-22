import { z } from 'zod';

export const groupFormSchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, 'O nome do grupo é obrigatório.')
    .max(80, 'O nome do grupo deve ter no máximo 80 caracteres.'),
  description: z
    .string()
    .trim()
    .max(255, 'A descrição deve ter no máximo 255 caracteres.')
});

export type GroupFormValues = z.infer<typeof groupFormSchema>;
