import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp } from '../../../test/renderApp';
import { server } from '../../../test/server';

describe('ForgotPasswordPage', () => {
  it('abre a partir do link na tela de login', async () => {
    const user = userEvent.setup();
    renderApp(['/entrar'], { session: null });

    await user.click(await screen.findByRole('link', { name: 'Esqueci minha senha' }));

    expect(await screen.findByRole('heading', { name: 'Recuperar senha' })).toBeInTheDocument();
  });

  it('valida o e-mail antes de enviar', async () => {
    const user = userEvent.setup();
    let calls = 0;
    server.use(
      http.post('*/api/v1/auth/password/forgot', () => {
        calls += 1;
        return new HttpResponse(null, { status: 202 });
      })
    );

    renderApp(['/recuperar-senha'], { session: null });
    await user.type(await screen.findByLabelText('E-mail'), 'invalido');
    await user.click(screen.getByRole('button', { name: 'Enviar link' }));

    expect(await screen.findByText('Informe um e-mail válido.')).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it('mostra sempre a mesma confirmação, sem revelar se a conta existe', async () => {
    const user = userEvent.setup();
    renderApp(['/recuperar-senha'], { session: null });

    await user.type(await screen.findByLabelText('E-mail'), 'qualquer@exemplo.com');
    await user.click(screen.getByRole('button', { name: 'Enviar link' }));

    expect(await screen.findByRole('status')).toHaveTextContent(
      'Se o e-mail estiver cadastrado, enviaremos um link de redefinição para o WhatsApp da conta.'
    );
  });
});
