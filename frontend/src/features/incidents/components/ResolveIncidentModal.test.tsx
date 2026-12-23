import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { sampleOpenIncident, sampleClosedIncident } from '../../../test/handlers';
import { server } from '../../../test/server';
import { EditIncidentDescriptionModal, ResolveIncidentModal } from './ResolveIncidentModal';

function renderModal(ui: React.ReactElement) {
  const client = new QueryClient({ defaultOptions: { mutations: { retry: false } } });
  return render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>);
}

function problem(status: number, detail: string, code?: string) {
  return HttpResponse.json(
    { status, title: 'Erro', detail, code },
    { status, headers: { 'content-type': 'application/problem+json' } }
  );
}

describe('ResolveIncidentModal', () => {
  it('exige descrição antes de resolver', async () => {
    const user = userEvent.setup();
    renderModal(<ResolveIncidentModal open incident={sampleOpenIncident} onClose={vi.fn()} />);

    await user.click(screen.getByRole('button', { name: 'Resolver incidente' }));

    expect(await screen.findByText('A descrição é obrigatória.')).toBeInTheDocument();
  });

  it('resolve, fecha o modal e envia a descrição', async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();
    let body: unknown;
    server.use(
      http.post('*/api/v1/incidents/:id/resolution', async ({ request }) => {
        body = await request.json();
        return HttpResponse.json({ ...sampleOpenIncident, status: 'ResolvedManually', isOngoing: false });
      })
    );
    renderModal(<ResolveIncidentModal open incident={sampleOpenIncident} onClose={onClose} />);

    await user.type(screen.getByLabelText('Descrição'), 'Reiniciado o serviço');
    await user.click(screen.getByRole('button', { name: 'Resolver incidente' }));

    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(body).toEqual({ description: 'Reiniciado o serviço' });
  });

  it('mostra a mensagem de conflito (já encerrado) e não fecha', async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();
    server.use(
      http.post('*/api/v1/incidents/:id/resolution', () =>
        problem(409, 'O incidente já está encerrado.', 'incident_already_closed')
      )
    );
    renderModal(<ResolveIncidentModal open incident={sampleOpenIncident} onClose={onClose} />);

    await user.type(screen.getByLabelText('Descrição'), 'x');
    await user.click(screen.getByRole('button', { name: 'Resolver incidente' }));

    expect(await screen.findByText('O incidente já está encerrado.')).toBeInTheDocument();
    expect(onClose).not.toHaveBeenCalled();
  });
});

describe('EditIncidentDescriptionModal', () => {
  it('mostra a descrição atual, salva e fecha', async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();
    server.use(
      http.put('*/api/v1/incidents/:id/description', () => HttpResponse.json(sampleClosedIncident))
    );
    renderModal(<EditIncidentDescriptionModal open incident={sampleClosedIncident} onClose={onClose} />);

    expect(screen.getByLabelText('Descrição')).toHaveValue('Causa: deploy com erro');
    await user.click(screen.getByRole('button', { name: 'Salvar descrição' }));

    await waitFor(() => expect(onClose).toHaveBeenCalled());
  });

  it('mostra a mensagem quando o incidente não existe mais (404)', async () => {
    const user = userEvent.setup();
    server.use(
      http.put('*/api/v1/incidents/:id/description', () => problem(404, 'O recurso solicitado não foi encontrado.'))
    );
    renderModal(<EditIncidentDescriptionModal open incident={sampleClosedIncident} onClose={vi.fn()} />);

    await user.click(screen.getByRole('button', { name: 'Salvar descrição' }));

    expect(await screen.findByText('O recurso solicitado não foi encontrado.')).toBeInTheDocument();
  });
});
