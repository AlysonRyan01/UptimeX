import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { server } from '../../../test/server';
import { renderApp } from '../../../test/renderApp';
import { sampleEndpoint, sampleGroup } from '../../../test/handlers';
import type { EndpointDto } from '../api/endpointsApi';

function pageOf(items: EndpointDto[], page = 1, pageSize = 20, totalItems = items.length, totalPages = 1) {
  return { items, page, pageSize, totalItems, totalPages };
}

describe('EndpointListPage', () => {
  it('renderiza endpoints com status, grupo e contagem', async () => {
    renderApp(['/endpoints']);

    expect(await screen.findByText('Health Check da API')).toBeInTheDocument();
    expect(screen.getByText('https://api.exemplo.com/health')).toBeInTheDocument();
    const table = screen.getByRole('table');
    expect(within(table).getByText('Produção')).toBeInTheDocument();
    expect(within(table).getByText('Online')).toBeInTheDocument();
    expect(within(table).getByText(/há /)).toBeInTheDocument();
    expect(screen.getByText(/Mostrando 1 de 1 endpoint/)).toBeInTheDocument();
  });

  it('busca endpoints ao digitar no filtro de busca', async () => {
    const user = userEvent.setup();
    const requestedUrls: string[] = [];

    server.use(
      http.get('*/api/v1/endpoints', ({ request }) => {
        requestedUrls.push(request.url);
        return HttpResponse.json(pageOf([sampleEndpoint]));
      })
    );

    renderApp(['/endpoints']);
    await screen.findByText('Health Check da API');

    await user.type(screen.getByLabelText('Buscar'), 'pagamentos');

    await waitFor(() => {
      expect(
        requestedUrls.some((url) => new URL(url).searchParams.get('search') === 'pagamentos')
      ).toBe(true);
    });
  });

  it('filtra por status e por grupo incluindo sem grupo', async () => {
    const user = userEvent.setup();
    const requestedUrls: string[] = [];

    server.use(
      http.get('*/api/v1/endpoints', ({ request }) => {
        requestedUrls.push(request.url);
        return HttpResponse.json(pageOf([sampleEndpoint]));
      }),
      http.get('*/api/v1/groups', () =>
        HttpResponse.json({
          items: [sampleGroup],
          page: 1,
          pageSize: 100,
          totalItems: 1,
          totalPages: 1
        })
      )
    );

    renderApp(['/endpoints']);
    await screen.findByText('Health Check da API');
    await screen.findByRole('option', { name: 'Produção' });

    await user.selectOptions(screen.getByLabelText('Status'), 'true');
    await waitFor(() => {
      expect(
        requestedUrls.some((url) => new URL(url).searchParams.get('isActive') === 'true')
      ).toBe(true);
    });

    await user.selectOptions(screen.getByLabelText('Grupo'), 'ungrouped');
    await waitFor(() => {
      expect(
        requestedUrls.some((url) => new URL(url).searchParams.get('ungrouped') === 'true')
      ).toBe(true);
    });

    await user.selectOptions(screen.getByLabelText('Grupo'), sampleGroup.id);
    await waitFor(() => {
      expect(
        requestedUrls.some(
          (url) => new URL(url).searchParams.get('groupId') === sampleGroup.id
        )
      ).toBe(true);
    });
  });

  it('navega entre páginas', async () => {
    const user = userEvent.setup();
    const requestedUrls: string[] = [];

    server.use(
      http.get('*/api/v1/endpoints', ({ request }) => {
        requestedUrls.push(request.url);
        const page = Number(new URL(request.url).searchParams.get('page') ?? '1');
        return HttpResponse.json(pageOf([sampleEndpoint], page, 20, 21, 2));
      })
    );

    renderApp(['/endpoints']);
    expect(await screen.findByText('Página 1 de 2')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Próxima' }));

    expect(await screen.findByText('Página 2 de 2')).toBeInTheDocument();
    expect(requestedUrls.some((url) => new URL(url).searchParams.get('page') === '2')).toBe(
      true
    );
  });

  it('exibe estado vazio quando não há endpoints', async () => {
    server.use(
      http.get('*/api/v1/endpoints', () => HttpResponse.json(pageOf([])))
    );

    renderApp(['/endpoints']);

    expect(await screen.findByText('Nenhum endpoint cadastrado')).toBeInTheDocument();
    expect(
      screen.getByRole('link', { name: 'Cadastrar endpoint' })
    ).toBeInTheDocument();
  });

  it('exibe estado vazio com filtros aplicados', async () => {
    renderApp(['/endpoints']);
    await screen.findByText('Health Check da API');

    server.use(http.get('*/api/v1/endpoints', () => HttpResponse.json(pageOf([]))));
    const user = userEvent.setup();
    await user.type(screen.getByLabelText('Buscar'), 'inexistente');

    expect(await screen.findByText('Nenhum endpoint encontrado')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Limpar filtros' })).toBeInTheDocument();
  });
});

describe('EndpointListPage - estado do monitoramento', () => {
  it('mostra Offline e Aguardando para endpoints sem sucesso', async () => {
    server.use(
      http.get('*/api/v1/endpoints', () =>
        HttpResponse.json(
          pageOf([
            { ...sampleEndpoint, id: 'a', name: 'Fora do ar', health: { ...sampleEndpoint.health, state: 'Offline', consecutiveFailures: 3, lastCheckSucceeded: false } },
            { ...sampleEndpoint, id: 'b', name: 'Novo', health: { ...sampleEndpoint.health, state: 'Waiting', lastCheckAt: null, lastCheckSucceeded: null } },
            { ...sampleEndpoint, id: 'c', name: 'Parado', isActive: false, health: { ...sampleEndpoint.health, state: 'Paused' } }
          ])
        )
      )
    );

    renderApp(['/endpoints']);
    await screen.findByText('Fora do ar');

    const table = screen.getByRole('table');
    expect(within(table).getByText('Offline')).toBeInTheDocument();
    expect(within(table).getByText('Aguardando', { selector: 'span' })).toBeInTheDocument();
    expect(within(table).getByText('Pausado')).toBeInTheDocument();
  });

  it('filtra por estado enviando o parâmetro state', async () => {
    const user = userEvent.setup();
    const states: (string | null)[] = [];
    server.use(
      http.get('*/api/v1/endpoints', ({ request }) => {
        states.push(new URL(request.url).searchParams.get('state'));
        return HttpResponse.json(pageOf([sampleEndpoint]));
      })
    );

    renderApp(['/endpoints']);
    await screen.findByText('Health Check da API');

    await user.selectOptions(screen.getByLabelText('Estado'), 'Offline');

    await waitFor(() => expect(states[states.length - 1]).toBe('Offline'));
  });
});
