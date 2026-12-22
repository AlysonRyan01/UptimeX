import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderApp } from '../../../test/renderApp';
import { sampleAuthResult } from '../../../test/handlers';
import { server } from '../../../test/server';

async function fillValidForm(user: ReturnType<typeof userEvent.setup>) {
  await user.type(await screen.findByLabelText('Nome'), 'Maria Silva');
  await user.type(screen.getByLabelText('E-mail'), 'maria@exemplo.com');
  await user.type(screen.getByLabelText('WhatsApp'), '+55 11 91234-5678');
  await user.type(screen.getByLabelText('Senha'), 'Senha-Segura-123');
}

describe('RegisterPage', () => {
  it('exibe erros por campo em PT-BR e não envia dados inválidos', async () => {
    const user = userEvent.setup();
    let calls = 0;
    server.use(
      http.post('*/api/v1/auth/register', () => {
        calls += 1;
        return HttpResponse.json(sampleAuthResult, { status: 201 });
      })
    );

    renderApp(['/cadastro'], { session: null });
    await user.type(await screen.findByLabelText('E-mail'), 'invalido');
    await user.type(screen.getByLabelText('WhatsApp'), '12');
    await user.type(screen.getByLabelText('Senha'), 'curta');
    await user.click(screen.getByRole('button', { name: 'Criar conta' }));

    expect(await screen.findByText('O nome é obrigatório.')).toBeInTheDocument();
    expect(screen.getByText('Informe um e-mail válido.')).toBeInTheDocument();
    expect(
      screen.getByText('Informe o WhatsApp com código do país e de 8 a 15 dígitos.')
    ).toBeInTheDocument();
    expect(screen.getByText('A senha deve ter no mínimo 10 caracteres.')).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it('cria a conta e leva à lista de endpoints', async () => {
    const user = userEvent.setup();
    let body: Record<string, unknown> = {};
    server.use(
      http.post('*/api/v1/auth/register', async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json(sampleAuthResult, { status: 201 });
      })
    );

    renderApp(['/cadastro'], { session: null });
    await fillValidForm(user);
    await user.click(screen.getByRole('button', { name: 'Criar conta' }));

    expect(await screen.findByRole('heading', { name: 'Endpoints' })).toBeInTheDocument();
    expect(body).toMatchObject({
      name: 'Maria Silva',
      email: 'maria@exemplo.com',
      whatsAppNumber: '+55 11 91234-5678',
      password: 'Senha-Segura-123'
    });
  });

  it('mostra o conflito de e-mail no campo e-mail', async () => {
    const user = userEvent.setup();
    server.use(
      http.post('*/api/v1/auth/register', () =>
        HttpResponse.json(
          { status: 409, title: 'Conflito', detail: 'Este e-mail já está cadastrado.', code: 'email_already_registered' },
          { status: 409, headers: { 'content-type': 'application/problem+json' } }
        )
      )
    );

    renderApp(['/cadastro'], { session: null });
    await fillValidForm(user);
    await user.click(screen.getByRole('button', { name: 'Criar conta' }));

    expect(await screen.findByText('Este e-mail já está cadastrado.')).toBeInTheDocument();
  });
});
