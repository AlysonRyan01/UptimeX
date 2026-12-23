import { render, screen } from '@testing-library/react';
import { INCIDENT_STATUSES } from '../api/incidentsApi';
import { IncidentStatusBadge } from './IncidentStatusBadge';

describe('IncidentStatusBadge', () => {
  it.each([
    ['Open', 'Em andamento'],
    ['ResolvedAutomatically', 'Resolvido automaticamente'],
    ['ResolvedManually', 'Resolvido manualmente'],
    ['ClosedByReactivation', 'Encerrado por reativação'],
    ['ClosedByDeletion', 'Encerrado por exclusão']
  ] as const)('mostra %s como "%s"', (status, label) => {
    render(<IncidentStatusBadge status={status} />);

    expect(screen.getByText(label)).toBeInTheDocument();
  });

  it('cobre todas as situações do contrato', () => {
    expect(INCIDENT_STATUSES).toHaveLength(5);
  });
});
