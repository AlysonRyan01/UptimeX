import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp, renderShell } from '../../test/renderApp';
import { sampleAuthResult, sampleUser } from '../../test/handlers';
import { server } from '../../test/server';

describe('AuthProvider', () => {
  it('restaura a sessão ao carregar a página por meio do refresh', async () => {
    server.use(http.post('*/api/v1/auth/refresh', () => HttpResponse.json(sampleAuthResult)));

    renderApp(['/endpoints'], { session: undefined });

    expect(await screen.findByRole('heading', { name: 'Endpoints' })).toBeInTheDocument();
  });

  it('sem cookie válido, a restauração falha e leva ao login', async () => {
    renderApp(['/endpoints'], { session: undefined });

    expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument();
  });

  it('renova a sessão ao receber 401 e repete a requisição', async () => {
    let refreshCalls = 0;
    server.use(
      http.get('*/api/v1/endpoints', ({ request }) =>
        request.headers.get('authorization') === 'Bearer token-renovado'
          ? HttpResponse.json({ items: [], page: 1, pageSize: 20, totalItems: 0, totalPages: 0 })
          : HttpResponse.json(
              { status: 401, title: 'Não autenticado' },
              { status: 401, headers: { 'content-type': 'application/problem+json' } }
            )
      ),
      http.post('*/api/v1/auth/refresh', () => {
        refreshCalls += 1;
        return HttpResponse.json({ ...sampleAuthResult, accessToken: 'token-renovado' });
      })
    );

    renderApp(['/endpoints']);

    expect(await screen.findByRole('heading', { name: 'Endpoints' })).toBeInTheDocument();
    await waitFor(() => expect(refreshCalls).toBe(1));
  });

  it('quando a renovação falha, limpa a sessão e redireciona para o login', async () => {
    server.use(
      http.get('*/api/v1/endpoints', () =>
        HttpResponse.json(
          { status: 401, title: 'Não autenticado' },
          { status: 401, headers: { 'content-type': 'application/problem+json' } }
        )
      )
    );

    renderApp(['/endpoints']);

    expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument();
  });

  it('o botão Sair chama o logout e volta ao login', async () => {
    const user = userEvent.setup();
    let logoutCalls = 0;
    server.use(
      http.post('*/api/v1/auth/logout', () => {
        logoutCalls += 1;
        return new HttpResponse(null, { status: 204 });
      })
    );

    renderShell(['/endpoints']);
    expect(await screen.findByText(sampleUser.name)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Sair' }));

    expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument();
    expect(logoutCalls).toBe(1);
    expect(screen.queryByRole('button', { name: 'Sair' })).not.toBeInTheDocument();
  });
});
