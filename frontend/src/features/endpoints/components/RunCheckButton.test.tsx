import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { renderWithProviders } from '../../../test/renderApp';
import { server } from '../../../test/server';
import { sampleEndpoint } from '../../../test/handlers';
import { RunCheckButton } from './RunCheckButton';

const url = `*/api/v1/endpoints/${sampleEndpoint.id}/checks`;
const problem = (status: number, code: string, detail: string) =>
  HttpResponse.json(
    { status, code, detail, title: detail },
    { status, headers: { 'content-type': 'application/problem+json' } }
  );

describe('RunCheckButton', () => {
  it('envia o pedido e avisa que foi aceito', async () => {
    const user = userEvent.setup();
    const onAccepted = vi.fn();
    let called = 0;
    server.use(
      http.post(url, () => {
        called += 1;
        return new HttpResponse(null, { status: 202 });
      })
    );

    renderWithProviders(<RunCheckButton endpointId={sampleEndpoint.id} onAccepted={onAccepted} />);
    await user.click(screen.getByRole('button', { name: 'Verificar agora' }));

    expect(await screen.findByText(/Verificação solicitada/)).toBeInTheDocument();
    expect(called).toBe(1);
    await waitFor(() => expect(onAccepted).toHaveBeenCalled());
  });

  it('mostra a mensagem quando já há verificação em andamento (409)', async () => {
    const user = userEvent.setup();
    server.use(
      http.post(url, () =>
        problem(409, 'check_in_progress', 'Já existe uma verificação deste endpoint em andamento.')
      )
    );

    renderWithProviders(<RunCheckButton endpointId={sampleEndpoint.id} />);
    await user.click(screen.getByRole('button', { name: 'Verificar agora' }));

    expect(await screen.findByText(/em andamento/)).toBeInTheDocument();
  });

  it('explica o limite de uso (429)', async () => {
    const user = userEvent.setup();
    server.use(http.post(url, () => problem(429, 'rate_limited', 'Muitas tentativas')));

    renderWithProviders(<RunCheckButton endpointId={sampleEndpoint.id} />);
    await user.click(screen.getByRole('button', { name: 'Verificar agora' }));

    expect(await screen.findByText(/Limite de verificações manuais/)).toBeInTheDocument();
  });

  it('fica desabilitado para endpoint pausado', () => {
    renderWithProviders(<RunCheckButton endpointId={sampleEndpoint.id} disabled />);

    expect(screen.getByRole('button', { name: 'Verificar agora' })).toBeDisabled();
  });
});
