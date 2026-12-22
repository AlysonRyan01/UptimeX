import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderWithProviders } from '../../../test/renderApp';
import { server } from '../../../test/server';
import { sampleEndpoint } from '../../../test/handlers';
import { EndpointActions } from './EndpointActions';

describe('EndpointActions', () => {
  it('alterna o status do endpoint via PATCH', async () => {
    const user = userEvent.setup();
    let patchBody: Record<string, unknown> | null = null;

    server.use(
      http.patch(`*/api/v1/endpoints/${sampleEndpoint.id}/status`, async ({ request }) => {
        patchBody = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json({ ...sampleEndpoint, isActive: false });
      })
    );

    renderWithProviders(<EndpointActions endpoint={sampleEndpoint} />);

    await user.click(screen.getByRole('button', { name: 'Desativar' }));

    await waitFor(() => expect(patchBody).toEqual({ isActive: false }));
    expect(await screen.findByText('Monitoramento desativado com sucesso.')).toBeInTheDocument();
  });

  it('ativa o endpoint inativo via PATCH', async () => {
    const user = userEvent.setup();
    let patchBody: Record<string, unknown> | null = null;

    server.use(
      http.patch(`*/api/v1/endpoints/${sampleEndpoint.id}/status`, async ({ request }) => {
        patchBody = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json({ ...sampleEndpoint, isActive: true });
      })
    );

    renderWithProviders(
      <EndpointActions endpoint={{ ...sampleEndpoint, isActive: false }} />
    );

    await user.click(screen.getByRole('button', { name: 'Ativar' }));

    await waitFor(() => expect(patchBody).toEqual({ isActive: true }));
    expect(await screen.findByText('Monitoramento ativado com sucesso.')).toBeInTheDocument();
  });

  it('cancela a exclusão sem chamar DELETE', async () => {
    const user = userEvent.setup();
    let deleteCalls = 0;

    server.use(
      http.delete(`*/api/v1/endpoints/${sampleEndpoint.id}`, () => {
        deleteCalls += 1;
        return new HttpResponse(null, { status: 204 });
      })
    );

    renderWithProviders(<EndpointActions endpoint={sampleEndpoint} />);

    await user.click(screen.getByRole('button', { name: 'Excluir' }));
    expect(screen.getByRole('dialog', { name: 'Excluir endpoint' })).toBeInTheDocument();
    expect(screen.getByText('Health Check da API')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Cancelar' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(deleteCalls).toBe(0);
  });

  it('confirma a exclusão chamando DELETE e exibindo toast', async () => {
    const user = userEvent.setup();
    let deleteCalls = 0;

    server.use(
      http.delete(`*/api/v1/endpoints/${sampleEndpoint.id}`, () => {
        deleteCalls += 1;
        return new HttpResponse(null, { status: 204 });
      })
    );

    renderWithProviders(<EndpointActions endpoint={sampleEndpoint} />);

    await user.click(screen.getByRole('button', { name: 'Excluir' }));
    await user.click(screen.getByRole('button', { name: 'Confirmar exclusão' }));

    await waitFor(() => expect(deleteCalls).toBe(1));
    expect(await screen.findByText('Endpoint excluído com sucesso.')).toBeInTheDocument();
  });

  it('exibe mensagem de erro quando a exclusão falha', async () => {
    const user = userEvent.setup();

    server.use(
      http.delete('*/api/v1/endpoints/*', () =>
        HttpResponse.json(
          { status: 404, detail: 'O recurso solicitado não foi encontrado.' },
          { status: 404, headers: { 'Content-Type': 'application/problem+json' } }
        )
      )
    );

    renderWithProviders(<EndpointActions endpoint={sampleEndpoint} />);

    await user.click(screen.getByRole('button', { name: 'Excluir' }));
    await user.click(screen.getByRole('button', { name: 'Confirmar exclusão' }));

    expect(
      await screen.findByText('O recurso solicitado não foi encontrado.')
    ).toBeInTheDocument();
  });
});
