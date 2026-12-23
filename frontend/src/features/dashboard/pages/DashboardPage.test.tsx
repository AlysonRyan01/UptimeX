import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { hubs } from '../../../test/fakeHub';
import { sampleDashboard } from '../../../test/handlers';
import { renderApp } from '../../../test/renderApp';
import { server } from '../../../test/server';

const respond = (body: object) =>
  server.use(http.get('*/api/v1/dashboard', () => HttpResponse.json(body)));

const card = (name: string) => screen.getByRole('group', { name });

describe('DashboardPage', () => {
  it('é a página inicial e mostra os indicadores', async () => {
    renderApp(['/']);

    expect(await screen.findByRole('group', { name: 'Endpoints monitorados' })).toHaveTextContent('5');
    expect(card('Online')).toHaveTextContent('2');
    expect(card('Offline')).toHaveTextContent('1');
    expect(card('Endpoints monitorados')).toHaveTextContent('1 aguardando · 1 pausados');
    expect(card('Disponibilidade geral')).toHaveTextContent('99,50%');
    expect(card('Tempo médio de resposta')).toHaveTextContent('121 ms');
    expect(card('Incidentes ativos')).toHaveTextContent('1');
  });

  it('mostra "Sem dados" quando não há base de cálculo', async () => {
    respond({ ...sampleDashboard, availabilityPercent: null, averageResponseTimeMs: null });

    renderApp(['/']);

    await screen.findByRole('group', { name: 'Online' });
    expect(card('Disponibilidade geral')).toHaveTextContent('Sem dados');
    expect(card('Tempo médio de resposta')).toHaveTextContent('Sem dados');
  });

  it('consulta o período escolhido', async () => {
    const user = userEvent.setup();
    const periods: (string | null)[] = [];
    server.use(
      http.get('*/api/v1/dashboard', ({ request }) => {
        periods.push(new URL(request.url).searchParams.get('period'));
        return HttpResponse.json(sampleDashboard);
      })
    );

    renderApp(['/']);
    await user.selectOptions(await screen.findByLabelText('Período'), '7d');

    await waitFor(() => expect(periods).toContain('7d'));
    expect(periods[0]).toBe('24h');
  });

  it('orienta o cadastro quando não há endpoints', async () => {
    respond({
      ...sampleDashboard,
      endpoints: { total: 0, online: 0, offline: 0, waiting: 0, paused: 0 }
    });

    renderApp(['/']);

    expect(await screen.findByRole('link', { name: 'Cadastrar endpoint' })).toHaveAttribute(
      'href',
      '/endpoints/new'
    );
  });

  it('mostra o erro e permite tentar novamente', async () => {
    const user = userEvent.setup();
    let fail = true;
    server.use(
      http.get('*/api/v1/dashboard', () =>
        fail
          ? HttpResponse.json({ status: 500, title: 'Erro', detail: 'Falhou.' }, { status: 500 })
          : HttpResponse.json(sampleDashboard)
      )
    );

    renderApp(['/']);
    const retry = await screen.findByRole('button', { name: 'Tentar novamente' });
    fail = false;
    await user.click(retry);

    expect(await screen.findByRole('group', { name: 'Online' })).toBeInTheDocument();
  });

  it('atualiza a tela quando o hub avisa de uma mudança', async () => {
    renderApp(['/']);
    await screen.findByRole('group', { name: 'Online' });

    respond({ ...sampleDashboard, activeIncidentCount: 7 });
    hubs[0].emitChanged();

    await waitFor(() => expect(card('Incidentes ativos')).toHaveTextContent('7'));
  });
});
