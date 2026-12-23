import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { sampleDashboard } from '../../../test/handlers';
import { renderApp } from '../../../test/renderApp';
import { server } from '../../../test/server';

const respond = (body: object) =>
  server.use(http.get('*/api/v1/dashboard', () => HttpResponse.json(body)));

describe('listas do dashboard', () => {
  it('lista incidentes e verificações com links para os detalhes', async () => {
    renderApp(['/']);

    const incidents = await screen.findByRole('region', { name: 'Incidentes ativos' });
    const checks = screen.getByRole('region', { name: 'Últimas verificações' });
    expect(within(incidents).getByRole('link', { name: 'API de pagamentos' })).toHaveAttribute(
      'href',
      `/endpoints/${sampleDashboard.activeIncidents[0].endpointId}`
    );
    expect(within(incidents).getByText('Monitoramento pausado')).toBeInTheDocument();
    expect(within(incidents).getByRole('link', { name: 'Ver todos os incidentes' })).toHaveAttribute(
      'href',
      '/incidents'
    );
    expect(within(checks).getByRole('link', { name: 'Health Check da API' })).toBeInTheDocument();
    expect(within(checks).getByText('120 ms')).toBeInTheDocument();
  });

  it('informa quando não há incidentes em andamento', async () => {
    respond({ ...sampleDashboard, activeIncidentCount: 0, activeIncidents: [] });

    renderApp(['/']);

    expect(await screen.findByText(/Nenhum incidente em andamento/)).toBeInTheDocument();
  });
});
