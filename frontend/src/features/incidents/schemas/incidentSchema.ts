import { z } from 'zod';

export const INCIDENT_DESCRIPTION_MAX = 1000;

export const incidentDescriptionSchema = z.object({
  description: z
    .string()
    .trim()
    .min(1, 'A descrição é obrigatória.')
    .max(
      INCIDENT_DESCRIPTION_MAX,
      `A descrição deve ter no máximo ${INCIDENT_DESCRIPTION_MAX} caracteres.`
    )
});

export type IncidentDescriptionValues = z.infer<typeof incidentDescriptionSchema>;
