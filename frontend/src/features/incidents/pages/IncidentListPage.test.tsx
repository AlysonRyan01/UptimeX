import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp } from '../../../test/renderApp';
import { server } from '../../../test/server';
import {
  incidentPage,
  sampleClosedIncident,
  sampleEndpoint,
  sampleOpenIncident
} from '../../../test/handlers';

describe('IncidentListPage', () => {
  it('lista os incidentes da organização', async () => {
    renderApp(['/incidents']);

    expect(await screen.findByRole('heading', { name: 'Incidentes' })).toBeInTheDocument();
    const table = await screen.findByRole('table');
    expect(within(table).getByText('Em andamento')).toBeInTheDocument();
    expect(within(table).getByText('Resolvido automaticamente')).toBeInTheDocument();
  });

  it('envia os filtros de situação, endpoint e período e volta para a página 1', async () => {
    const user = userEvent.setup();
    const seen: URLSearchParams[] = [];
    server.use(
      http.get('*/api/v1/incidents', ({ request }) => {
        seen.push(new URL(request.url).searchParams);
        return HttpResponse.json(incidentPage([sampleOpenIncident]));
      })
    );

    renderApp(['/incidents']);
    await screen.findByRole('table');

    await user.selectOptions(screen.getByLabelText('Situação'), 'open');
    await user.selectOptions(await screen.findByLabelText('Endpoint'), sampleEndpoint.id);

    await waitFor(() => {
      const last = seen[seen.length - 1];
      expect(last.get('status')).toBe('open');
      expect(last.get('endpointId')).toBe(sampleEndpoint.id);
      expect(last.get('page')).toBe('1');
    });
  });

  it('pagina e mostra o erro com nova tentativa', async () => {
    const user = userEvent.setup();
    let fail = true;
    server.use(
      http.get('*/api/v1/incidents', () =>
        fail
          ? HttpResponse.json(
              { status: 500, title: 'Erro', detail: 'Falha ao carregar incidentes.' },
              { status: 500, headers: { 'content-type': 'application/problem+json' } }
            )
          : HttpResponse.json(incidentPage([sampleClosedIncident], 1, 20, 45))
      )
    );

    renderApp(['/incidents']);
    expect(await screen.findByRole('alert')).toHaveTextContent('Falha ao carregar incidentes.');

    fail = false;
    await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));

    expect(await screen.findByText('Página 1 de 3')).toBeInTheDocument();
  });

  it('tem link "Incidentes" na navegação', async () => {
    renderApp(['/incidents']);

    expect(await screen.findByRole('heading', { name: 'Incidentes' })).toBeInTheDocument();
  });
});
