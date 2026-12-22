import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp } from '../../../test/renderApp';
import { server } from '../../../test/server';

describe('ResetPasswordPage', () => {
  afterEach(() => {
    window.history.replaceState(null, '', '/');
  });

  it('lê o token do fragmento e o remove da barra de endereço', async () => {
    window.history.replaceState(null, '', '/redefinir-senha#token=abc123');

    renderApp(['/redefinir-senha#token=abc123'], { session: null });

    expect(await screen.findByLabelText('Nova senha')).toBeInTheDocument();
    await waitFor(() => expect(window.location.hash).toBe(''));
    expect(document.head.querySelector('meta[name="referrer"]')).toHaveAttribute('content', 'no-referrer');
  });

  it('sem token no endereço, orienta a solicitar um novo link', async () => {
    renderApp(['/redefinir-senha'], { session: null });

    expect(await screen.findByRole('alert')).toHaveTextContent('inválido ou expirou');
    expect(screen.getByRole('link', { name: 'Solicitar novo link' })).toBeInTheDocument();
  });

  it('valida a senha e a confirmação sem enviar dados inválidos', async () => {
    const user = userEvent.setup();
    let calls = 0;
    server.use(
      http.post('*/api/v1/auth/password/reset', () => {
        calls += 1;
        return new HttpResponse(null, { status: 204 });
      })
    );

    renderApp(['/redefinir-senha#token=abc123'], { session: null });
    await user.type(await screen.findByLabelText('Nova senha'), 'curta');
    await user.type(screen.getByLabelText('Confirmar nova senha'), 'outra');
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }));

    expect(await screen.findByText('A senha deve ter no mínimo 10 caracteres.')).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it('exige que a confirmação seja igual à nova senha', async () => {
    const user = userEvent.setup();
    renderApp(['/redefinir-senha#token=abc123'], { session: null });

    await user.type(await screen.findByLabelText('Nova senha'), 'Nova-Senha-456');
    await user.type(screen.getByLabelText('Confirmar nova senha'), 'Nova-Senha-999');
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }));

    expect(await screen.findByText('As senhas não conferem.')).toBeInTheDocument();
  });

  it('redefine com sucesso e leva ao login', async () => {
    const user = userEvent.setup();
    let body: unknown;
    server.use(
      http.post('*/api/v1/auth/password/reset', async ({ request }) => {
        body = await request.json();
        return new HttpResponse(null, { status: 204 });
      })
    );

    renderApp(['/redefinir-senha#token=abc123'], { session: null });
    await user.type(await screen.findByLabelText('Nova senha'), 'Nova-Senha-456');
    await user.type(screen.getByLabelText('Confirmar nova senha'), 'Nova-Senha-456');
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }));

    expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument();
    expect(body).toEqual({ token: 'abc123', newPassword: 'Nova-Senha-456' });
  });

  it('mostra a mensagem quando o token é recusado pela API', async () => {
    const user = userEvent.setup();
    server.use(
      http.post('*/api/v1/auth/password/reset', () =>
        HttpResponse.json(
          {
            status: 400,
            title: 'Dados inválidos',
            errors: { token: ['O link de redefinição é inválido ou expirou. Solicite um novo.'] }
          },
          { status: 400, headers: { 'content-type': 'application/problem+json' } }
        )
      )
    );

    renderApp(['/redefinir-senha#token=usado'], { session: null });
    await user.type(await screen.findByLabelText('Nova senha'), 'Nova-Senha-456');
    await user.type(screen.getByLabelText('Confirmar nova senha'), 'Nova-Senha-456');
    await user.click(screen.getByRole('button', { name: 'Redefinir senha' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('inválido ou expirou');
    expect(screen.getByRole('link', { name: 'Solicitar novo link' })).toBeInTheDocument();
  });
});
