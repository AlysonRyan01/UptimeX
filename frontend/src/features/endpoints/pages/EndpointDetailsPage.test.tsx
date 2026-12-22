import { screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { server } from '../../../test/server';
import { renderApp } from '../../../test/renderApp';
import { sampleEndpoint } from '../../../test/handlers';

describe('EndpointDetailsPage', () => {
  it('exibe todos os campos de configuração do endpoint', async () => {
    server.use(
      http.get(`*/api/v1/endpoints/${sampleEndpoint.id}`, () =>
        HttpResponse.json(sampleEndpoint)
      )
    );

    renderApp([`/endpoints/${sampleEndpoint.id}`]);

    expect(
      await screen.findByRole('heading', { name: 'Health Check da API' })
    ).toBeInTheDocument();
    expect(screen.getAllByText('https://api.exemplo.com/health').length).toBeGreaterThan(0);
    expect(screen.getByText('GET')).toBeInTheDocument();
    expect(screen.getByText('300 segundos')).toBeInTheDocument();
    expect(screen.getByText('30 segundos')).toBeInTheDocument();
    expect(screen.getByText('200')).toBeInTheDocument();
    expect(screen.getByText('Produção')).toBeInTheDocument();
    expect(screen.getAllByText('Online').length).toBeGreaterThanOrEqual(1);
    expect(screen.getByText('Criado em')).toBeInTheDocument();
    expect(screen.getByText('Atualizado em')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Editar' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Desativar' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Excluir' })).toBeInTheDocument();
  });

  it('exibe estado de não encontrado para 404', async () => {
    server.use(
      http.get(`*/api/v1/endpoints/${sampleEndpoint.id}`, () =>
        HttpResponse.json(
          {
            type: 'https://httpstatuses.com/404',
            title: 'Recurso não encontrado',
            status: 404,
            detail: 'O recurso solicitado não foi encontrado.'
          },
          { status: 404, headers: { 'Content-Type': 'application/problem+json' } }
        )
      )
    );

    renderApp([`/endpoints/${sampleEndpoint.id}`]);

    expect(await screen.findByText('Endpoint não encontrado')).toBeInTheDocument();
    expect(
      screen.getByRole('link', { name: 'Voltar para endpoints' })
    ).toHaveAttribute('href', '/endpoints');
  });

  it('exibe erro genérico com opção de tentar novamente', async () => {
    let attempts = 0;
    server.use(
      http.get(`*/api/v1/endpoints/${sampleEndpoint.id}`, () => {
        attempts += 1;
        if (attempts === 1) {
          return HttpResponse.json(
            { status: 500, detail: 'Erro inesperado ao consultar o endpoint.' },
            { status: 500, headers: { 'Content-Type': 'application/problem+json' } }
          );
        }

        return HttpResponse.json(sampleEndpoint);
      })
    );

    renderApp([`/endpoints/${sampleEndpoint.id}`]);

    expect(
      await screen.findByText('Erro inesperado ao consultar o endpoint.')
    ).toBeInTheDocument();

    const userEvent = (await import('@testing-library/user-event')).default;
    const user = userEvent.setup();
    await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));

    expect(
      await screen.findByRole('heading', { name: 'Health Check da API' })
    ).toBeInTheDocument();
  });
});

describe('EndpointDetailsPage - monitoramento', () => {
  it('mostra o estado atual, o botão Verificar agora e o histórico', async () => {
    server.use(
      http.get(`*/api/v1/endpoints/${sampleEndpoint.id}`, () => HttpResponse.json(sampleEndpoint))
    );

    renderApp([`/endpoints/${sampleEndpoint.id}`]);

    expect(await screen.findByText('Estado atual')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Verificar agora' })).toBeEnabled();
    expect(await screen.findByText('Histórico de verificações')).toBeInTheDocument();
    expect(await screen.findByText('Nenhuma verificação ainda')).toBeInTheDocument();
  });

  it('desabilita Verificar agora e mostra Pausado quando o endpoint está desativado', async () => {
    server.use(
      http.get(`*/api/v1/endpoints/${sampleEndpoint.id}`, () =>
        HttpResponse.json({
          ...sampleEndpoint,
          isActive: false,
          health: { ...sampleEndpoint.health, state: 'Paused' }
        })
      )
    );

    renderApp([`/endpoints/${sampleEndpoint.id}`]);

    expect(await screen.findByText('Estado atual')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Verificar agora' })).toBeDisabled();
    expect(screen.getAllByText('Pausado').length).toBeGreaterThanOrEqual(1);
  });
});
