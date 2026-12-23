import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp, renderWithProviders } from '../../../test/renderApp';
import { server } from '../../../test/server';
import { IncidentNotificationsModal } from './IncidentNotificationsModal';

const incidentId = '55555555-5555-4555-8555-555555555555';

function renderModal() {
  return renderWithProviders(
    <IncidentNotificationsModal open incidentId={incidentId} onClose={() => undefined} />
  );
}

describe('IncidentNotificationsModal', () => {
  it('lista os avisos com tipo, destinatário, situação e motivo em português', async () => {
    renderModal();

    const table = await screen.findByRole('table');
    expect(within(table).getAllByText('Abertura')).toHaveLength(2);
    expect(within(table).getByText('Ana Souza')).toBeInTheDocument();
    expect(within(table).getByText('Enviado')).toBeInTheDocument();
    expect(within(table).getByText('Falhou')).toBeInTheDocument();
    expect(within(table).getByText('Tempo de tentativas esgotado')).toBeInTheDocument();
  });

  it('mostra o estado vazio', async () => {
    server.use(
      http.get('*/api/v1/incidents/:id/notifications', () => HttpResponse.json({ items: [] }))
    );
    renderModal();

    expect(await screen.findByText('Nenhum aviso foi gerado para este incidente.')).toBeInTheDocument();
  });

  it('mostra o erro e permite tentar novamente', async () => {
    const user = userEvent.setup();
    let fail = true;
    server.use(
      http.get('*/api/v1/incidents/:id/notifications', () =>
        fail
          ? HttpResponse.json(
              { title: 'Não encontrado', status: 404, detail: 'Recurso não encontrado.' },
              { status: 404 }
            )
          : HttpResponse.json({ items: [] })
      )
    );
    renderModal();

    expect(await screen.findByRole('alert')).toHaveTextContent('Recurso não encontrado.');
    fail = false;
    await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));

    expect(await screen.findByText('Nenhum aviso foi gerado para este incidente.')).toBeInTheDocument();
  });

  it('abre a partir da lista de incidentes pelo botão "Avisos enviados"', async () => {
    const user = userEvent.setup();
    renderApp(['/incidents']);

    const buttons = await screen.findAllByRole('button', { name: 'Avisos enviados' });
    await user.click(buttons[0]);

    expect(await screen.findByText('Ana Souza')).toBeInTheDocument();
  });
});
