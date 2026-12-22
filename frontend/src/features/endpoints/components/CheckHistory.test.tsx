import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderWithProviders } from '../../../test/renderApp';
import { server } from '../../../test/server';
import { sampleEndpoint } from '../../../test/handlers';
import type { CheckHistoryDto } from '../api/endpointsApi';
import { CheckHistory } from './CheckHistory';

const url = `*/api/v1/endpoints/${sampleEndpoint.id}/checks`;

const history: CheckHistoryDto = {
  items: [
    {
      id: 'a1',
      origin: 'Automatic',
      startedAt: '2026-12-22T10:05:00Z',
      durationMs: 130,
      isSuccess: true,
      statusCode: 200,
      responseTimeMs: 120,
      failureCategory: null,
      failureMessage: null
    },
    {
      id: 'a2',
      origin: 'Manual',
      startedAt: '2026-12-22T10:00:00Z',
      durationMs: 60,
      isSuccess: false,
      statusCode: 500,
      responseTimeMs: 55,
      failureCategory: 'UnexpectedStatusCode',
      failureMessage: 'O destino respondeu com o código 500, que não está entre os esperados.'
    }
  ],
  page: 1,
  pageSize: 20,
  totalCount: 2,
  summary: { total: 2, successes: 1, failures: 1, successRate: 50, averageResponseTimeMs: 87.5 }
};

describe('CheckHistory', () => {
  it('mostra as verificações, a origem e o resumo', async () => {
    server.use(http.get(url, () => HttpResponse.json(history)));

    renderWithProviders(<CheckHistory endpointId={sampleEndpoint.id} />);

    expect(await screen.findByText(/código 500/)).toBeInTheDocument();
    expect(within(screen.getByRole('table')).getByText('Sucesso')).toBeInTheDocument();
    expect(screen.getByText('Manual')).toBeInTheDocument();
    expect(screen.getByText('50.0%')).toBeInTheDocument();
    expect(screen.getByText('88 ms')).toBeInTheDocument();
  });

  it('envia os filtros de resultado e código HTTP e volta para a página 1', async () => {
    const user = userEvent.setup();
    const seen: URLSearchParams[] = [];
    server.use(
      http.get(url, ({ request }) => {
        seen.push(new URL(request.url).searchParams);
        return HttpResponse.json(history);
      })
    );

    renderWithProviders(<CheckHistory endpointId={sampleEndpoint.id} />);
    await screen.findByText(/código 500/);

    await user.selectOptions(screen.getByLabelText('Resultado'), 'failure');
    await user.type(screen.getByLabelText('Código HTTP'), '500');

    await waitFor(() => {
      const last = seen[seen.length - 1];
      expect(last.get('result')).toBe('failure');
      expect(last.get('statusCode')).toBe('500');
      expect(last.get('page')).toBe('1');
    });
  });

  it('pagina o histórico', async () => {
    const user = userEvent.setup();
    const pages: string[] = [];
    server.use(
      http.get(url, ({ request }) => {
        const page = new URL(request.url).searchParams.get('page') ?? '1';
        pages.push(page);
        return HttpResponse.json({ ...history, page: Number(page), totalCount: 45 });
      })
    );

    renderWithProviders(<CheckHistory endpointId={sampleEndpoint.id} />);
    await screen.findByText('Página 1 de 3');

    await user.click(screen.getByRole('button', { name: 'Próxima' }));

    expect(await screen.findByText('Página 2 de 3')).toBeInTheDocument();
    expect(pages).toContain('2');
  });

  it('mostra estado vazio sem verificações e com filtros', async () => {
    const user = userEvent.setup();
    server.use(
      http.get(url, () =>
        HttpResponse.json({
          items: [],
          page: 1,
          pageSize: 20,
          totalCount: 0,
          summary: { total: 0, successes: 0, failures: 0, successRate: null, averageResponseTimeMs: null }
        })
      )
    );

    renderWithProviders(<CheckHistory endpointId={sampleEndpoint.id} />);
    expect(await screen.findByText('Nenhuma verificação ainda')).toBeInTheDocument();

    await user.selectOptions(screen.getByLabelText('Resultado'), 'success');
    expect(await screen.findByText('Nenhuma verificação encontrada')).toBeInTheDocument();
  });

  it('mostra erro e permite tentar novamente', async () => {
    const user = userEvent.setup();
    let fail = true;
    server.use(
      http.get(url, () =>
        fail
          ? HttpResponse.json(
              { status: 500, title: 'Erro', detail: 'Falha ao carregar o histórico.' },
              { status: 500, headers: { 'content-type': 'application/problem+json' } }
            )
          : HttpResponse.json(history)
      )
    );

    renderWithProviders(<CheckHistory endpointId={sampleEndpoint.id} />);
    expect(await screen.findByRole('alert')).toHaveTextContent('Falha ao carregar o histórico.');

    fail = false;
    await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));

    expect(await screen.findByText(/código 500/)).toBeInTheDocument();
  });
});
