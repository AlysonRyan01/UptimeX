import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp } from '../../../test/renderApp';
import { server } from '../../../test/server';
import { sampleEndpoint } from '../../../test/handlers';

describe('NotificationPreferencesPage', () => {
  it('mostra o estado atual e lista os endpoints', async () => {
    renderApp(['/notifications']);

    expect(await screen.findByRole('heading', { name: 'Notificações' })).toBeInTheDocument();
    expect(await screen.findByLabelText('Receber avisos de incidentes')).toBeChecked();
    const table = await screen.findByRole('table');
    expect(within(table).getByText('Health Check da API')).toBeInTheDocument();
    expect(within(table).getByText('Ativos')).toBeInTheDocument();
  });

  it('desliga os avisos com uma interação', async () => {
    const user = userEvent.setup();
    let body: unknown = null;
    server.use(
      http.put('*/api/v1/notifications/preferences', async ({ request }) => {
        body = await request.json();
        return HttpResponse.json({ incidentAlertsEnabled: false, mutedEndpointIds: [] });
      })
    );
    renderApp(['/notifications']);

    await user.click(await screen.findByLabelText('Receber avisos de incidentes'));

    await waitFor(() => expect(body).toEqual({ incidentAlertsEnabled: false }));
  });

  it('silencia e reativa os avisos de um endpoint', async () => {
    const user = userEvent.setup();
    let muted: string[] = [];
    const calls: string[] = [];
    server.use(
      http.get('*/api/v1/notifications/preferences', () =>
        HttpResponse.json({ incidentAlertsEnabled: true, mutedEndpointIds: muted })
      ),
      http.put('*/api/v1/notifications/preferences/muted-endpoints/:id', ({ params }) => {
        muted = [params.id as string];
        calls.push(`PUT ${params.id}`);
        return new HttpResponse(null, { status: 204 });
      }),
      http.delete('*/api/v1/notifications/preferences/muted-endpoints/:id', ({ params }) => {
        muted = [];
        calls.push(`DELETE ${params.id}`);
        return new HttpResponse(null, { status: 204 });
      })
    );
    renderApp(['/notifications']);

    await user.click(await screen.findByRole('button', { name: 'Silenciar' }));
    expect(await screen.findByRole('button', { name: 'Reativar avisos' })).toBeInTheDocument();
    expect(screen.getByText('Silenciados')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Reativar avisos' }));
    expect(await screen.findByRole('button', { name: 'Silenciar' })).toBeInTheDocument();
    expect(calls).toEqual([`PUT ${sampleEndpoint.id}`, `DELETE ${sampleEndpoint.id}`]);
  });

  it('mostra o erro com nova tentativa quando as preferências falham', async () => {
    const user = userEvent.setup();
    let fail = true;
    server.use(
      http.get('*/api/v1/notifications/preferences', () =>
        fail
          ? HttpResponse.json({ title: 'Erro', status: 500, detail: 'Falha ao carregar.' }, { status: 500 })
          : HttpResponse.json({ incidentAlertsEnabled: true, mutedEndpointIds: [] })
      )
    );
    renderApp(['/notifications']);

    expect(await screen.findByRole('alert')).toHaveTextContent('Falha ao carregar.');
    fail = false;
    await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));

    expect(await screen.findByLabelText('Receber avisos de incidentes')).toBeInTheDocument();
  });
});
