import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { incidentPage, sampleClosedIncident, sampleOpenIncident } from '../../../test/handlers';
import { IncidentList, type IncidentListProps } from './IncidentList';

function renderList(props: Partial<IncidentListProps> = {}) {
  const onPageChange = vi.fn();
  const onRetry = vi.fn();
  render(
    <MemoryRouter>
      <IncidentList
        data={incidentPage([sampleOpenIncident, sampleClosedIncident])}
        isPending={false}
        error={null}
        onRetry={onRetry}
        page={1}
        onPageChange={onPageChange}
        hasFilters={false}
        showEndpoint
        {...props}
      />
    </MemoryRouter>
  );
  return { onPageChange, onRetry };
}

describe('IncidentList', () => {
  it('mostra incidentes com situação, duração em andamento, motivo e descrição', () => {
    renderList();

    const table = screen.getByRole('table');
    expect(within(table).getAllByRole('link', { name: 'Health Check da API' })).toHaveLength(2);
    expect(within(table).getByText('Em andamento')).toBeInTheDocument();
    expect(within(table).getByText(/1 h 2 min/)).toBeInTheDocument();
    expect(within(table).getByText(/em andamento/i, { selector: 'span[data-ongoing]' })).toBeInTheDocument();
    expect(within(table).getByText('Resolvido automaticamente')).toBeInTheDocument();
    expect(within(table).getByText('30 min')).toBeInTheDocument();
    expect(within(table).getByText('o destino respondeu com o código 500')).toBeInTheDocument();
    expect(within(table).getByText('Causa: deploy com erro')).toBeInTheDocument();
    expect(screen.getByText('2 incidentes')).toBeInTheDocument();
  });

  it('mostra o indicador de monitoramento pausado', () => {
    renderList({ data: incidentPage([{ ...sampleOpenIncident, monitoringPaused: true }]) });

    expect(screen.getByText('Pausado')).toBeInTheDocument();
  });

  it('esconde a coluna de endpoint quando a lista é de um endpoint', () => {
    renderList({ showEndpoint: false });

    expect(screen.queryByRole('columnheader', { name: 'Endpoint' })).not.toBeInTheDocument();
  });

  it('trata a descrição como texto simples', () => {
    const risky = { ...sampleClosedIncident, description: '<img src=x onerror=alert(1)>' };
    renderList({ data: incidentPage([risky]) });

    expect(screen.getByText('<img src=x onerror=alert(1)>')).toBeInTheDocument();
    expect(document.querySelector('img')).toBeNull();
  });

  it('pagina a lista', async () => {
    const user = userEvent.setup();
    const { onPageChange } = renderList({ data: incidentPage([sampleOpenIncident], 1, 20, 45) });

    expect(screen.getByText('Página 1 de 3')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Próxima' }));

    expect(onPageChange).toHaveBeenCalledWith(2);
  });

  it('mostra estados de carregamento, vazio, vazio com filtros e erro com nova tentativa', async () => {
    const user = userEvent.setup();
    const loading = render(
      <MemoryRouter>
        <IncidentList data={undefined} isPending error={null} onRetry={vi.fn()} page={1} onPageChange={vi.fn()} hasFilters={false} />
      </MemoryRouter>
    );
    expect(screen.getByRole('status')).toHaveTextContent('Carregando incidentes...');
    loading.unmount();

    const empty = render(
      <MemoryRouter>
        <IncidentList data={incidentPage([])} isPending={false} error={null} onRetry={vi.fn()} page={1} onPageChange={vi.fn()} hasFilters={false} />
      </MemoryRouter>
    );
    expect(screen.getByText('Nenhum incidente registrado')).toBeInTheDocument();
    empty.unmount();

    const filtered = render(
      <MemoryRouter>
        <IncidentList data={incidentPage([])} isPending={false} error={null} onRetry={vi.fn()} page={1} onPageChange={vi.fn()} hasFilters />
      </MemoryRouter>
    );
    expect(screen.getByText('Nenhum incidente encontrado')).toBeInTheDocument();
    filtered.unmount();

    const onRetry = vi.fn();
    render(
      <MemoryRouter>
        <IncidentList data={undefined} isPending={false} error={new Error('falhou')} onRetry={onRetry} page={1} onPageChange={vi.fn()} hasFilters={false} />
      </MemoryRouter>
    );
    expect(screen.getByRole('alert')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));
    expect(onRetry).toHaveBeenCalled();
  });
});
