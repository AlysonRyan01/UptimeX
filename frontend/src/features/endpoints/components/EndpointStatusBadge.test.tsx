import { render, screen } from '@testing-library/react';
import { sampleEndpoint } from '../../../test/handlers';
import { EndpointHealthCard } from './EndpointHealthCard';
import { EndpointStatusBadge } from './EndpointStatusBadge';

describe('EndpointStatusBadge', () => {
  it.each([
    ['Online', 'Online'],
    ['Offline', 'Offline'],
    ['Waiting', 'Aguardando'],
    ['Paused', 'Pausado']
  ] as const)('mostra o estado %s como "%s"', (state, label) => {
    render(<EndpointStatusBadge state={state} />);

    expect(screen.getByText(label)).toBeInTheDocument();
  });
});

describe('EndpointHealthCard', () => {
  it('mostra última verificação, tempo e falhas consecutivas', () => {
    render(<EndpointHealthCard health={sampleEndpoint.health} />);

    expect(screen.getByText('Estado atual')).toBeInTheDocument();
    expect(screen.getByText('Online')).toBeInTheDocument();
    expect(screen.getByText('120 ms')).toBeInTheDocument();
    expect(screen.getByText('Sucesso (HTTP 200)')).toBeInTheDocument();
  });

  it('explica quando ainda não houve verificação', () => {
    render(
      <EndpointHealthCard
        health={{
          ...sampleEndpoint.health,
          state: 'Waiting',
          lastCheckAt: null,
          lastCheckSucceeded: null,
          lastStatusCode: null,
          lastResponseTimeMs: null,
          lastStateChangedAt: null
        }}
      />
    );

    expect(screen.getByText('Ainda não verificado')).toBeInTheDocument();
    expect(screen.getByText('Aguardando')).toBeInTheDocument();
  });

  it('mostra a mensagem da última falha', () => {
    render(
      <EndpointHealthCard
        health={{
          ...sampleEndpoint.health,
          state: 'Offline',
          consecutiveFailures: 3,
          lastCheckSucceeded: false,
          lastFailureMessage: 'O destino não respondeu dentro do tempo limite.'
        }}
      />
    );

    expect(screen.getByText('O destino não respondeu dentro do tempo limite.')).toBeInTheDocument();
    expect(screen.getByText('3')).toBeInTheDocument();
  });
});
