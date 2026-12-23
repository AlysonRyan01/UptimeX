import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp } from '../../../test/renderApp';
import { server } from '../../../test/server';
import { sampleEndpoint } from '../../../test/handlers';

describe('MuteEndpointButton nos detalhes do endpoint', () => {
  it('mostra o botão e silencia o endpoint', async () => {
    const user = userEvent.setup();
    const calls: string[] = [];
    server.use(
      http.get('*/api/v1/endpoints/:id', () => HttpResponse.json(sampleEndpoint)),
      http.put('*/api/v1/notifications/preferences/muted-endpoints/:id', ({ params }) => {
        calls.push(params.id as string);
        return new HttpResponse(null, { status: 204 });
      })
    );
    renderApp([`/endpoints/${sampleEndpoint.id}`]);

    await user.click(await screen.findByRole('button', { name: 'Silenciar avisos deste endpoint' }));

    await waitFor(() => expect(calls).toEqual([sampleEndpoint.id]));
  });

  it('mostra "Reativar avisos" quando o endpoint já está silenciado', async () => {
    server.use(
      http.get('*/api/v1/endpoints/:id', () => HttpResponse.json(sampleEndpoint)),
      http.get('*/api/v1/notifications/preferences', () =>
        HttpResponse.json({ incidentAlertsEnabled: true, mutedEndpointIds: [sampleEndpoint.id] })
      )
    );
    renderApp([`/endpoints/${sampleEndpoint.id}`]);

    expect(await screen.findByRole('button', { name: 'Reativar avisos' })).toBeInTheDocument();
  });
});
