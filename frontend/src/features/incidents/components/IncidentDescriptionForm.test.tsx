import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError } from '../../../lib/http/problemDetails';
import { IncidentDescriptionForm } from './IncidentDescriptionForm';

function setup(onSubmit = vi.fn().mockResolvedValue(undefined)) {
  const onCancel = vi.fn();
  render(
    <IncidentDescriptionForm submitLabel="Salvar" onSubmit={onSubmit} onCancel={onCancel} />
  );
  return { onSubmit, onCancel, user: userEvent.setup() };
}

describe('IncidentDescriptionForm', () => {
  it('exige a descrição', async () => {
    const { user, onSubmit } = setup();

    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByText('A descrição é obrigatória.')).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('limita a 1000 caracteres', async () => {
    const { user, onSubmit } = setup();

    await user.click(screen.getByLabelText('Descrição'));
    await user.paste('a'.repeat(1001));
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(
      await screen.findByText('A descrição deve ter no máximo 1000 caracteres.')
    ).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('envia o texto aparado', async () => {
    const { user, onSubmit } = setup();

    await user.type(screen.getByLabelText('Descrição'), '  causa: deploy  ');
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(onSubmit).toHaveBeenCalledWith('causa: deploy');
  });

  it('mostra a mensagem do servidor quando o envio falha', async () => {
    const failing = vi
      .fn()
      .mockRejectedValue(new ApiError(409, {
        status: 409,
        title: 'Conflito',
        detail: 'O incidente já está encerrado.',
        code: 'incident_already_closed'
      }));
    const { user } = setup(failing);

    await user.type(screen.getByLabelText('Descrição'), 'x');
    await user.click(screen.getByRole('button', { name: 'Salvar' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('O incidente já está encerrado.');
  });
});
