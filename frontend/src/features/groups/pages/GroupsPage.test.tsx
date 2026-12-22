import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { server } from '../../../test/server';
import { renderApp } from '../../../test/renderApp';
import { sampleGroup } from '../../../test/handlers';

function groupsPage(items = [sampleGroup]) {
  return {
    items,
    page: 1,
    pageSize: 100,
    totalItems: items.length,
    totalPages: items.length > 0 ? 1 : 0
  };
}

describe('GroupsPage', () => {
  it('lista grupos com descrição e contagem de endpoints', async () => {
    renderApp(['/groups']);

    expect(await screen.findByText('Produção')).toBeInTheDocument();
    expect(screen.getByText('Ambiente de produção')).toBeInTheDocument();
    expect(screen.getByText('1')).toBeInTheDocument();
    expect(screen.getByText('1 grupo')).toBeInTheDocument();
  });

  it('exibe estado vazio quando não há grupos', async () => {
    server.use(
      http.get('*/api/v1/groups', () => HttpResponse.json(groupsPage([])))
    );

    renderApp(['/groups']);

    expect(await screen.findByText('Nenhum grupo cadastrado')).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: /grupo/i }).length).toBeGreaterThan(0);
  });

  it('cria um grupo com nome e descrição', async () => {
    const user = userEvent.setup();
    let submittedBody: Record<string, unknown> | null = null;

    server.use(
      http.post('*/api/v1/groups', async ({ request }) => {
        submittedBody = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json(
          {
            ...sampleGroup,
            id: '44444444-4444-4444-8444-444444444444',
            name: 'Staging',
            description: 'Ambiente de testes',
            endpointCount: 0
          },
          { status: 201, headers: { Location: '/api/v1/groups/44444444-4444-4444-8444-444444444444' } }
        );
      })
    );

    renderApp(['/groups']);
    await screen.findByText('Produção');

    await user.click(screen.getByRole('button', { name: 'Novo grupo' }));
    await screen.findByRole('dialog', { name: 'Novo grupo' });

    await user.type(screen.getByLabelText('Nome'), 'Staging');
    await user.type(screen.getByLabelText('Descrição'), 'Ambiente de testes');
    await user.click(screen.getByRole('button', { name: 'Salvar grupo' }));

    await waitFor(() =>
      expect(submittedBody).toEqual({
        name: 'Staging',
        description: 'Ambiente de testes'
      })
    );
    expect(await screen.findByText('Grupo criado com sucesso.')).toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('envia descrição nula quando o campo fica vazio', async () => {
    const user = userEvent.setup();
    let submittedBody: Record<string, unknown> | null = null;

    server.use(
      http.post('*/api/v1/groups', async ({ request }) => {
        submittedBody = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json(
          { ...sampleGroup, id: '55555555-5555-4555-8555-555555555555', name: 'QA', description: null, endpointCount: 0 },
          { status: 201 }
        );
      })
    );

    renderApp(['/groups']);
    await screen.findByText('Produção');

    await user.click(screen.getByRole('button', { name: 'Novo grupo' }));
    await user.type(screen.getByLabelText('Nome'), 'QA');
    await user.click(screen.getByRole('button', { name: 'Salvar grupo' }));

    await waitFor(() => expect(submittedBody).toEqual({ name: 'QA', description: null }));
  });

  it('exibe erro de nome duplicado retornado pela API', async () => {
    const user = userEvent.setup();

    server.use(
      http.post('*/api/v1/groups', () =>
        HttpResponse.json(
          {
            type: 'https://httpstatuses.com/409',
            title: 'Conflito',
            status: 409,
            detail: 'Já existe um grupo com este nome.',
            code: 'group_name_conflict'
          },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } }
        )
      )
    );

    renderApp(['/groups']);
    await screen.findByText('Produção');

    await user.click(screen.getByRole('button', { name: 'Novo grupo' }));
    await user.type(screen.getByLabelText('Nome'), 'Produção');
    await user.click(screen.getByRole('button', { name: 'Salvar grupo' }));

    expect(await screen.findByText('Já existe um grupo com este nome.')).toBeInTheDocument();
  });

  it('valida nome obrigatório no formulário de grupo', async () => {
    const user = userEvent.setup();
    renderApp(['/groups']);
    await screen.findByText('Produção');

    await user.click(screen.getByRole('button', { name: 'Novo grupo' }));
    await user.click(screen.getByRole('button', { name: 'Salvar grupo' }));

    expect(await screen.findByText('O nome do grupo é obrigatório.')).toBeInTheDocument();
  });

  it('renomeia um grupo existente', async () => {
    const user = userEvent.setup();
    let submittedBody: Record<string, unknown> | null = null;
    let targetId: string | null = null;

    server.use(
      http.put('*/api/v1/groups/*', async ({ request }) => {
        targetId = request.url.split('/').pop() ?? null;
        submittedBody = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json({ ...sampleGroup, name: 'Produção BR' });
      })
    );

    renderApp(['/groups']);
    await screen.findByText('Produção');

    await user.click(screen.getByRole('button', { name: 'Renomear' }));
    await screen.findByRole('dialog', { name: 'Renomear grupo' });
    expect(screen.getByLabelText('Nome')).toHaveValue('Produção');

    await user.clear(screen.getByLabelText('Nome'));
    await user.type(screen.getByLabelText('Nome'), 'Produção BR');
    await user.click(screen.getByRole('button', { name: 'Salvar grupo' }));

    await waitFor(() =>
      expect(submittedBody).toEqual({
        name: 'Produção BR',
        description: 'Ambiente de produção'
      })
    );
    expect(targetId).toBe(sampleGroup.id);
    expect(await screen.findByText('Grupo atualizado com sucesso.')).toBeInTheDocument();
  });

  it('exclui um grupo após confirmação mantendo endpoints sem grupo', async () => {
    const user = userEvent.setup();
    let deleteCalls = 0;
    let deletedUrl: string | null = null;

    server.use(
      http.delete('*/api/v1/groups/*', ({ request }) => {
        deleteCalls += 1;
        deletedUrl = request.url;
        return new HttpResponse(null, { status: 204 });
      })
    );

    renderApp(['/groups']);
    await screen.findByText('Produção');

    await user.click(screen.getByRole('button', { name: 'Excluir' }));
    expect(screen.getByRole('dialog', { name: 'Excluir grupo' })).toBeInTheDocument();
    expect(
      screen.getByText(/Os\s+1 endpoints vinculados serão mantidos sem grupo\./)
    ).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Cancelar' }));
    expect(deleteCalls).toBe(0);

    await user.click(screen.getByRole('button', { name: 'Excluir' }));
    await user.click(screen.getByRole('button', { name: 'Confirmar exclusão' }));

    await waitFor(() => expect(deleteCalls).toBe(1));
    expect(deletedUrl).toContain(sampleGroup.id);
    expect(await screen.findByText('Grupo excluído com sucesso.')).toBeInTheDocument();
  });
});
