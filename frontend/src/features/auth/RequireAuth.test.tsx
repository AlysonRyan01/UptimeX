import { screen } from '@testing-library/react';
import { renderApp } from '../../test/renderApp';

describe('RequireAuth', () => {
  it('redireciona rotas protegidas para o login quando não há sessão', async () => {
    renderApp(['/endpoints'], { session: null });

    expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Endpoints' })).not.toBeInTheDocument();
  });

  it('permite o acesso às rotas protegidas com sessão ativa', async () => {
    renderApp(['/endpoints']);

    expect(await screen.findByRole('heading', { name: 'Endpoints' })).toBeInTheDocument();
  });

  it('redireciona login e cadastro para a área autenticada quando já há sessão', async () => {
    renderApp(['/entrar']);

    expect(await screen.findByRole('heading', { name: 'Endpoints' })).toBeInTheDocument();
  });

  it('redireciona o cadastro para a área autenticada quando já há sessão', async () => {
    renderApp(['/cadastro']);

    expect(await screen.findByRole('heading', { name: 'Endpoints' })).toBeInTheDocument();
  });
});
