import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { server } from '../../../test/server';
import { AvailabilityCard } from './AvailabilityCard';

function renderCard(endpointId?: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <AvailabilityCard endpointId={endpointId} />
    </QueryClientProvider>
  );
}

const body = (percent: number | null, extra = {}) => ({
  from: '2026-12-21T12:00:00Z',
  to: '2026-12-22T12:00:00Z',
  availabilityPercent: percent,
  incidentCount: 2,
  downtimeSeconds: 3725,
  monitoredSeconds: 86400,
  ...extra
});

describe('AvailabilityCard', () => {
  it('mostra percentual, incidentes e tempo indisponível do endpoint', async () => {
    server.use(http.get('*/api/v1/endpoints/:id/availability', () => HttpResponse.json(body(99.57))));
    renderCard('11111111-1111-4111-8111-111111111111');

    expect(await screen.findByText('99,57%')).toBeInTheDocument();
    expect(screen.getByText('2')).toBeInTheDocument();
    expect(screen.getByText('1 h 2 min')).toBeInTheDocument();
  });

  it('mostra "Sem dados" quando não há tempo monitorado', async () => {
    server.use(http.get('*/api/v1/incidents/availability', () => HttpResponse.json(body(null, { endpointsConsidered: 0 }))));
    renderCard();

    expect(await screen.findByText('Sem dados')).toBeInTheDocument();
    expect(screen.getByText('Endpoints considerados')).toBeInTheDocument();
  });

  it('envia from/to ao trocar o período', async () => {
    const user = userEvent.setup();
    const spans: number[] = [];
    server.use(
      http.get('*/api/v1/incidents/availability', ({ request }) => {
        const url = new URL(request.url);
        spans.push(
          (new Date(url.searchParams.get('to')!).getTime() - new Date(url.searchParams.get('from')!).getTime()) /
            3_600_000
        );
        return HttpResponse.json(body(100));
      })
    );
    renderCard();
    await screen.findByText('100,00%');

    await user.selectOptions(screen.getByLabelText('Período'), '7d');

    await waitFor(() => expect(spans).toContain(168));
    expect(spans[0]).toBe(24);
  });

  it('mostra o erro com nova tentativa', async () => {
    server.use(
      http.get('*/api/v1/incidents/availability', () =>
        HttpResponse.json(
          { status: 500, title: 'Erro', detail: 'Falha ao calcular.' },
          { status: 500, headers: { 'content-type': 'application/problem+json' } }
        )
      )
    );
    renderCard();

    expect(await screen.findByRole('alert')).toHaveTextContent('Falha ao calcular.');
    expect(screen.getByRole('button', { name: 'Tentar novamente' })).toBeInTheDocument();
  });

  it('mostra o carregamento', () => {
    server.use(http.get('*/api/v1/incidents/availability', () => new Promise(() => undefined)));
    renderCard();

    expect(screen.getByRole('status')).toHaveTextContent('Carregando disponibilidade...');
  });
});
