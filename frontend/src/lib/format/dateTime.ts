export function formatDateTime(value: string | null | undefined): string {
  if (!value) {
    return '—';
  }

  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return value;
  }

  return new Intl.DateTimeFormat('pt-BR', {
    dateStyle: 'short',
    timeStyle: 'medium'
  }).format(date);
}

export function formatRelativeTime(value: string | null | undefined, now = Date.now()): string {
  if (!value) {
    return 'Nunca verificado';
  }

  const diffSeconds = Math.max(0, Math.round((now - new Date(value).getTime()) / 1000));
  if (diffSeconds < 60) {
    return 'há instantes';
  }

  const minutes = Math.floor(diffSeconds / 60);
  if (minutes < 60) {
    return `há ${minutes} min`;
  }

  const hours = Math.floor(minutes / 60);
  if (hours < 24) {
    return `há ${hours} h`;
  }

  return `há ${Math.floor(hours / 24)} d`;
}
