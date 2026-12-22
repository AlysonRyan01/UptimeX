import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { server } from '../../../test/server';
import { renderApp } from '../../../test/renderApp';
import { sampleEndpoint } from '../../../test/handlers';

describe('EndpointEditPage', () => {
  beforeEach(() => {
    server.use(
      http.get(`*/api/v1/endpoints/${sampleEndpoint.id}`, () =>
        HttpResponse.json(sampleEndpoint)
      )
    );
  });

  it('carrega os dados atuais e exibe erros de validação sem enviar', async () => {
    const user = userEvent.setup();
    let putCalls = 0;
    server.use(
      http.put('*/api/v1/endpoints/*', () => {
        putCalls += 1;
        return HttpResponse.json(sampleEndpoint);
      })
    );

    renderApp([`/endpoints/${sampleEndpoint.id}/edit`]);

    expect(
      await screen.findByRole('heading', { name: 'Editar endpoint' })
    ).toBeInTheDocument();
    expect(screen.getByLabelText('Nome')).toHaveValue('Health Check da API');
    expect(screen.getByLabelText('URL')).toHaveValue('https://api.exemplo.com/health');
    await screen.findByRole('option', { name: 'Produção' });

    await user.clear(screen.getByLabelText('Nome'));
    await user.click(screen.getByRole('button', { name: 'Salvar endpoint' }));

    expect(await screen.findByText('O nome do endpoint é obrigatório.')).toBeInTheDocument();
    expect(putCalls).toBe(0);
  });

  it('valida timeout maior que o intervalo', async () => {
    const user = userEvent.setup();
    renderApp([`/endpoints/${sampleEndpoint.id}/edit`]);
    await screen.findByRole('heading', { name: 'Editar endpoint' });

    await user.clear(screen.getByLabelText('Intervalo (segundos)'));
    await user.type(screen.getByLabelText('Intervalo (segundos)'), '60');
    await user.clear(screen.getByLabelText('Timeout (segundos)'));
    await user.type(screen.getByLabelText('Timeout (segundos)'), '90');
    await user.click(screen.getByRole('button', { name: 'Salvar endpoint' }));

    expect(
      await screen.findByText('O timeout não pode ser maior que o intervalo de monitoramento.')
    ).toBeInTheDocument();
  });

  it('envia a atualização completa e retorna aos detalhes', async () => {
    const user = userEvent.setup();
    let submittedBody: Record<string, unknown> | null = null;
    const updated = {
      ...sampleEndpoint,
      name: 'Health Check Atualizado',
      method: 'HEAD',
      expectedStatusCodes: [200, 204],
      group: null
    };

    server.use(
      http.put(`*/api/v1/endpoints/${sampleEndpoint.id}`, async ({ request }) => {
        submittedBody = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json(updated);
      }),
      http.get(`*/api/v1/endpoints/${sampleEndpoint.id}`, () => HttpResponse.json(updated))
    );

    renderApp([`/endpoints/${sampleEndpoint.id}/edit`]);
    await screen.findByRole('heading', { name: 'Editar endpoint' });
    await screen.findByRole('option', { name: 'Produção' });

    await user.clear(screen.getByLabelText('Nome'));
    await user.type(screen.getByLabelText('Nome'), 'Health Check Atualizado');
    await user.selectOptions(screen.getByLabelText('Método HTTP'), 'HEAD');
    await user.clear(screen.getByLabelText('Códigos HTTP esperados'));
    await user.type(screen.getByLabelText('Códigos HTTP esperados'), '200, 204');
    await user.selectOptions(screen.getByLabelText('Grupo'), '');

    await user.click(screen.getByRole('button', { name: 'Salvar endpoint' }));

    await waitFor(() => expect(submittedBody).not.toBeNull());
    expect(submittedBody).toEqual({
      name: 'Health Check Atualizado',
      url: 'https://api.exemplo.com/health',
      method: 'HEAD',
      intervalSeconds: 300,
      timeoutSeconds: 30,
      expectedStatusCodes: [200, 204],
      groupId: null
    });

    expect(await screen.findByText('Endpoint atualizado com sucesso.')).toBeInTheDocument();
    expect(
      await screen.findByRole('heading', { name: 'Health Check Atualizado' })
    ).toBeInTheDocument();
  });
});
