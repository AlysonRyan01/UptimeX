import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { server } from '../../../test/server';
import { renderApp } from '../../../test/renderApp';
import { sampleEndpoint } from '../../../test/handlers';

describe('EndpointFormPage', () => {
  it('preenche os valores padrão do formulário', async () => {
    renderApp(['/endpoints/new']);

    expect(await screen.findByRole('heading', { name: 'Novo endpoint' })).toBeInTheDocument();
    expect(screen.getByLabelText('Método HTTP')).toHaveValue('GET');
    expect(screen.getByLabelText('Intervalo (segundos)')).toHaveValue(300);
    expect(screen.getByLabelText('Timeout (segundos)')).toHaveValue(30);
    expect(screen.getByLabelText('Códigos HTTP esperados')).toHaveValue('200');
    expect(screen.getByLabelText('Monitoramento ativo')).toBeChecked();
    expect(await screen.findByRole('option', { name: 'Produção' })).toBeInTheDocument();
  });

  it('exibe erros de validação em PT-BR e não envia requisição inválida', async () => {
    const user = userEvent.setup();
    let postCalls = 0;
    server.use(
      http.post('*/api/v1/endpoints', () => {
        postCalls += 1;
        return HttpResponse.json(sampleEndpoint, { status: 201 });
      })
    );

    renderApp(['/endpoints/new']);
    await screen.findByRole('heading', { name: 'Novo endpoint' });

    await user.type(screen.getByLabelText('URL'), 'ftp://invalida');
    await user.click(screen.getByRole('button', { name: 'Salvar endpoint' }));

    expect(await screen.findByText('O nome do endpoint é obrigatório.')).toBeInTheDocument();
    expect(
      screen.getByText('A URL deve ser um endereço HTTP ou HTTPS absoluto válido.')
    ).toBeInTheDocument();
    expect(postCalls).toBe(0);

    await user.clear(screen.getByLabelText('Intervalo (segundos)'));
    await user.type(screen.getByLabelText('Intervalo (segundos)'), '10');
    await user.clear(screen.getByLabelText('Timeout (segundos)'));
    await user.type(screen.getByLabelText('Timeout (segundos)'), '30');
    await user.click(screen.getByRole('button', { name: 'Salvar endpoint' }));

    expect(
      await screen.findByText('O intervalo deve ser de no mínimo 30 segundos.')
    ).toBeInTheDocument();
    expect(postCalls).toBe(0);
  });

  it('envia o endpoint personalizado e navega para os detalhes', async () => {
    const user = userEvent.setup();
    let submittedBody: Record<string, unknown> | null = null;
    const created = {
      ...sampleEndpoint,
      id: '33333333-3333-4333-8333-333333333333',
      name: 'Pagamentos',
      url: 'https://api.exemplo.com/pagamentos',
      method: 'POST',
      intervalSeconds: 60,
      timeoutSeconds: 15,
      expectedStatusCodes: [200, 204],
      isActive: false,
      group: null
    };

    server.use(
      http.post('*/api/v1/endpoints', async ({ request }) => {
        submittedBody = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json(created, {
          status: 201,
          headers: { Location: `/api/v1/endpoints/${created.id}` }
        });
      }),
      http.get(`*/api/v1/endpoints/${created.id}`, () => HttpResponse.json(created))
    );

    renderApp(['/endpoints/new']);
    await screen.findByRole('heading', { name: 'Novo endpoint' });

    await user.type(screen.getByLabelText('Nome'), 'Pagamentos');
    await user.type(screen.getByLabelText('URL'), 'https://api.exemplo.com/pagamentos');
    await user.selectOptions(screen.getByLabelText('Método HTTP'), 'POST');
    await user.clear(screen.getByLabelText('Intervalo (segundos)'));
    await user.type(screen.getByLabelText('Intervalo (segundos)'), '60');
    await user.clear(screen.getByLabelText('Timeout (segundos)'));
    await user.type(screen.getByLabelText('Timeout (segundos)'), '15');
    await user.clear(screen.getByLabelText('Códigos HTTP esperados'));
    await user.type(screen.getByLabelText('Códigos HTTP esperados'), '200, 204');
    await user.click(screen.getByLabelText('Monitoramento ativo'));

    await user.click(screen.getByRole('button', { name: 'Salvar endpoint' }));

    await waitFor(() => expect(submittedBody).not.toBeNull());
    expect(submittedBody).toEqual({
      name: 'Pagamentos',
      url: 'https://api.exemplo.com/pagamentos',
      method: 'POST',
      intervalSeconds: 60,
      timeoutSeconds: 15,
      expectedStatusCodes: [200, 204],
      isActive: false,
      groupId: null
    });

    expect(await screen.findByText('Endpoint criado com sucesso.')).toBeInTheDocument();
    expect(await screen.findByRole('heading', { name: 'Pagamentos' })).toBeInTheDocument();
  });

  it('mapeia erros de ProblemDetails retornados pela API para os campos', async () => {
    const user = userEvent.setup();
    server.use(
      http.post('*/api/v1/endpoints', () =>
        HttpResponse.json(
          {
            type: 'https://httpstatuses.com/400',
            title: 'Erro de validação',
            status: 400,
            detail: 'Foram encontrados erros de validação.',
            code: 'validation_error',
            errors: { name: ['Já existe um endpoint com este nome.'] }
          },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } }
        )
      )
    );

    renderApp(['/endpoints/new']);
    await screen.findByRole('heading', { name: 'Novo endpoint' });

    await user.type(screen.getByLabelText('Nome'), 'Pagamentos');
    await user.type(screen.getByLabelText('URL'), 'https://api.exemplo.com/health');
    await user.click(screen.getByRole('button', { name: 'Salvar endpoint' }));

    expect(
      await screen.findByText('Já existe um endpoint com este nome.')
    ).toBeInTheDocument();
  });
});
