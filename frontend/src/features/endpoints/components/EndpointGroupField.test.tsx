import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { server } from '../../../test/server';
import { renderWithProviders } from '../../../test/renderApp';
import { EndpointGroupField } from './EndpointGroupField';

function GroupFieldHarness({ onChange }: { onChange: (value: string) => void }) {
  const [value, setValue] = React.useState('');

  return (
    <EndpointGroupField
      value={value}
      onChange={(next) => {
        setValue(next);
        onChange(next);
      }}
    />
  );
}

import React from 'react';

describe('EndpointGroupField', () => {
  it('lista grupos e a opção sem grupo', async () => {
    renderWithProviders(<GroupFieldHarness onChange={() => undefined} />);

    expect(await screen.findByRole('option', { name: 'Produção' })).toBeInTheDocument();
    expect(screen.getByRole('option', { name: 'Sem grupo' })).toBeInTheDocument();
    expect(screen.getByLabelText('Grupo')).toHaveValue('');
  });

  it('seleciona um grupo e permite voltar para sem grupo', async () => {
    const user = userEvent.setup();
    const selected: string[] = [];

    renderWithProviders(<GroupFieldHarness onChange={(value) => selected.push(value)} />);
    await screen.findByRole('option', { name: 'Produção' });

    const select = screen.getByLabelText('Grupo');
    await user.selectOptions(select, '22222222-2222-4222-8222-222222222222');
    expect(select).toHaveValue('22222222-2222-4222-8222-222222222222');

    await user.selectOptions(select, '');
    expect(select).toHaveValue('');
    expect(selected).toEqual(['22222222-2222-4222-8222-222222222222', '']);
  });

  it('mantém a opção sem grupo quando não há grupos cadastrados', async () => {
    server.use(
      http.get('*/api/v1/groups', () =>
        HttpResponse.json({
          items: [],
          page: 1,
          pageSize: 100,
          totalItems: 0,
          totalPages: 0
        })
      )
    );

    renderWithProviders(<GroupFieldHarness onChange={() => undefined} />);

    expect(await screen.findByRole('option', { name: 'Sem grupo' })).toBeInTheDocument();
    expect(screen.queryByRole('option', { name: 'Produção' })).not.toBeInTheDocument();
  });
});
