export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  code?: string;
  errors?: Record<string, string[]>;
  traceId?: string;
}

export class ApiError extends Error {
  readonly status: number;
  readonly problem: ProblemDetails;

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? 'Não foi possível concluir a requisição.');
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }

  get code(): string | undefined {
    return this.problem.code;
  }

  get detail(): string {
    return this.problem.detail ?? this.problem.title ?? this.message;
  }

  get fieldErrors(): Record<string, string[]> {
    return this.problem.errors ?? {};
  }
}

export function isProblemDetails(value: unknown): value is ProblemDetails {
  return typeof value === 'object' && value !== null;
}

export function parseProblemDetails(payload: unknown, status: number): ProblemDetails {
  if (isProblemDetails(payload)) {
    return {
      ...payload,
      status: typeof payload.status === 'number' ? payload.status : status
    };
  }

  if (typeof payload === 'string' && payload.trim().length > 0) {
    return { status, detail: payload };
  }

  return {
    status,
    title: status === 404 ? 'Recurso não encontrado' : 'Erro inesperado',
    detail:
      status === 404
        ? 'O recurso solicitado não foi encontrado.'
        : 'Não foi possível concluir a requisição. Tente novamente.'
  };
}
