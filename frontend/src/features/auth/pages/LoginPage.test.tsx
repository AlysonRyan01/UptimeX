import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp } from '../../../test/renderApp';
import { sampleAuthResult } from '../../../test/handlers';
import { server } from '../../../test/server';

describe('LoginPage', () => {
  it('valida os campos obrigatórios antes de enviar', async () => {
    const user = userEvent.setup();
    let calls = 0;
    server.use(
      http.post('*/api/v1/auth/login', () => {
        calls += 1;
        return HttpResponse.json(sampleAuthResult);
      })
    );

    renderApp(['/entrar'], { session: null });
    await user.click(await screen.findByRole('button', { name: 'Entrar' }));

    expect(await screen.findByText('Informe o e-mail.')).toBeInTheDocument();
    expect(screen.getByText('Informe a senha.')).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it('entra com sucesso e leva à lista de endpoints', async () => {
    const user = userEvent.setup();
    let body: unknown;
    server.use(
      http.post('*/api/v1/auth/login', async ({ request }) => {
        body = await request.json();
        return HttpResponse.json(sampleAuthResult);
      })
    );

    renderApp(['/entrar'], { session: null });
    await user.type(await screen.findByLabelText('E-mail'), 'maria@exemplo.com');
    await user.type(screen.getByLabelText('Senha'), 'Senha-Segura-123');
    await user.click(screen.getByRole('button', { name: 'Entrar' }));

    expect(await screen.findByRole('heading', { name: 'Endpoints' })).toBeInTheDocument();
    expect(body).toEqual({ email: 'maria@exemplo.com', password: 'Senha-Segura-123' });
  });

  it('mostra mensagem genérica quando as credenciais são inválidas', async () => {
    const user = userEvent.setup();
    server.use(
      http.post('*/api/v1/auth/login', () =>
        HttpResponse.json(
          {
            status: 401,
            title: 'Não autenticado',
            detail: 'E-mail ou senha incorretos, ou muitas tentativas. Tente novamente em alguns minutos.',
            code: 'invalid_credentials'
          },
          { status: 401, headers: { 'content-type': 'application/problem+json' } }
        )
      )
    );

    renderApp(['/entrar'], { session: null });
    await user.type(await screen.findByLabelText('E-mail'), 'maria@exemplo.com');
    await user.type(screen.getByLabelText('Senha'), 'senha-errada-123');
    await user.click(screen.getByRole('button', { name: 'Entrar' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('E-mail ou senha incorretos');
    expect(screen.getByRole('heading', { name: 'Entrar' })).toBeInTheDocument();
  });

  it('volta ao destino originalmente solicitado depois de entrar', async () => {
    const user = userEvent.setup();

    renderApp(['/groups'], { session: null });
    expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument();

    await user.type(screen.getByLabelText('E-mail'), 'maria@exemplo.com');
    await user.type(screen.getByLabelText('Senha'), 'Senha-Segura-123');
    await user.click(screen.getByRole('button', { name: 'Entrar' }));

    await waitFor(async () =>
      expect(await screen.findByRole('heading', { name: 'Grupos' })).toBeInTheDocument()
    );
  });
});
