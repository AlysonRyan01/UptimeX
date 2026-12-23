import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderShell } from '../test/renderApp';
import { sampleUser } from '../test/handlers';

const menu = () => document.getElementById('menu-principal')!;

describe('AppShell', () => {
  it('mostra o menu com o item da página atual em destaque', async () => {
    renderShell(['/groups']);

    const nav = await screen.findByRole('navigation', { name: 'Navegação principal' });
    const labels = within(nav)
      .getAllByRole('link')
      .map((link) => link.textContent);
    expect(labels).toEqual(['Dashboard', 'Endpoints', 'Grupos', 'Incidentes', 'Notificações']);
    expect(within(nav).getByRole('link', { name: 'Grupos' })).toHaveAttribute('aria-current', 'page');
    expect(within(nav).getByRole('link', { name: 'Dashboard' })).not.toHaveAttribute('aria-current');
    expect(screen.getByText(sampleUser.name)).toBeInTheDocument();
  });

  it('abre a gaveta pelo botão e fecha ao navegar ou pelo botão de fechar', async () => {
    const user = userEvent.setup();
    renderShell(['/groups']);
    // Os botões da gaveta só aparecem em telas estreitas; o jsdom não avalia media queries.
    const open = await screen.findByLabelText('Abrir menu');
    expect(menu()).toHaveAttribute('data-open', 'false');

    await user.click(open);
    expect(menu()).toHaveAttribute('data-open', 'true');
    await user.click(within(menu()).getByRole('link', { name: 'Incidentes' }));
    expect(menu()).toHaveAttribute('data-open', 'false');

    await user.click(open);
    await user.click(screen.getByLabelText('Fechar menu'));
    expect(menu()).toHaveAttribute('data-open', 'false');
  });

  it('não mostra o menu nas telas anônimas', async () => {
    renderShell(['/entrar'], { session: null });

    expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument();
    expect(screen.queryByRole('navigation', { name: 'Navegação principal' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Sair' })).not.toBeInTheDocument();
  });
});
