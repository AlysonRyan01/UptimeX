import { useState } from 'react';
import { Badge } from '../../../components/ui/Badge';
import { Button } from '../../../components/ui/Button';
import { EmptyState } from '../../../components/ui/EmptyState';
import { Modal } from '../../../components/ui/Modal';
import { useToast } from '../../../components/ui/Toast';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import type { GroupDto } from '../api/groupsApi';
import { GroupFormModal } from '../components/GroupFormModal';
import {
  useCreateGroup,
  useDeleteGroup,
  useGroups,
  useUpdateGroup
} from '../hooks/useGroups';

export function GroupsPage() {
  const { showToast } = useToast();
  const groupsQuery = useGroups();
  const createMutation = useCreateGroup();
  const updateMutation = useUpdateGroup();
  const deleteMutation = useDeleteGroup();

  const [isCreateOpen, setIsCreateOpen] = useState(false);
  const [editingGroup, setEditingGroup] = useState<GroupDto | null>(null);
  const [deletingGroup, setDeletingGroup] = useState<GroupDto | null>(null);

  const groups = groupsQuery.data?.items ?? [];
  const totalItems = groupsQuery.data?.totalItems ?? 0;

  return (
    <section className={pageStyles.page}>
      <div className={pageStyles.pageHeader}>
        <div>
          <p className={pageStyles.eyebrow}>Organização</p>
          <h1 className={pageStyles.title}>Grupos</h1>
          <p className={pageStyles.subtitle}>
            Agrupe endpoints por projeto ou ambiente. Excluir um grupo mantém os endpoints
            cadastrados, apenas removendo o vínculo.
          </p>
        </div>
        <div className={pageStyles.actions}>
          <Button onClick={() => setIsCreateOpen(true)}>Novo grupo</Button>
        </div>
      </div>

      <div className={pageStyles.card}>
        {groupsQuery.isPending ? (
          <p className={pageStyles.loading} role="status">
            Carregando grupos...
          </p>
        ) : groupsQuery.isError ? (
          <div className={pageStyles.cardBody}>
            <div className={pageStyles.errorBox} role="alert">
              <span>{getErrorMessage(groupsQuery.error)}</span>
              <Button variant="secondary" onClick={() => void groupsQuery.refetch()}>
                Tentar novamente
              </Button>
            </div>
          </div>
        ) : groups.length === 0 ? (
          <EmptyState
            title="Nenhum grupo cadastrado"
            description="Crie grupos para organizar seus endpoints por projeto, ambiente ou time."
            action={<Button onClick={() => setIsCreateOpen(true)}>Criar grupo</Button>}
          />
        ) : (
          <>
            <div className={pageStyles.tableWrap}>
              <table className={pageStyles.table}>
                <thead>
                  <tr>
                    <th>Nome</th>
                    <th>Descrição</th>
                    <th>Endpoints</th>
                    <th>Ações</th>
                  </tr>
                </thead>
                <tbody>
                  {groups.map((group) => (
                    <tr key={group.id}>
                      <td className={pageStyles.cellStrong}>{group.name}</td>
                      <td className={pageStyles.cellMuted}>
                        {group.description ?? <span>Sem descrição</span>}
                      </td>
                      <td>
                        <Badge tone="info">{group.endpointCount}</Badge>
                      </td>
                      <td>
                        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                          <Button
                            variant="secondary"
                            onClick={() => setEditingGroup(group)}
                          >
                            Renomear
                          </Button>
                          <Button
                            variant="danger"
                            onClick={() => setDeletingGroup(group)}
                          >
                            Excluir
                          </Button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className={pageStyles.pagination}>
              <span className={pageStyles.paginationInfo}>
                {totalItems} {totalItems === 1 ? 'grupo' : 'grupos'}
              </span>
            </div>
          </>
        )}
      </div>

      <GroupFormModal
        open={isCreateOpen}
        mode="create"
        isSubmitting={createMutation.isPending}
        onClose={() => setIsCreateOpen(false)}
        onSubmit={async (values) => {
          await createMutation.mutateAsync({
            name: values.name,
            description: values.description.trim() === '' ? null : values.description
          });
          setIsCreateOpen(false);
          showToast('Grupo criado com sucesso.');
        }}
      />

      <GroupFormModal
        open={editingGroup !== null}
        mode="edit"
        group={editingGroup}
        isSubmitting={updateMutation.isPending}
        onClose={() => setEditingGroup(null)}
        onSubmit={async (values) => {
          if (!editingGroup) {
            return;
          }

          await updateMutation.mutateAsync({
            id: editingGroup.id,
            input: {
              name: values.name,
              description: values.description.trim() === '' ? null : values.description
            }
          });
          setEditingGroup(null);
          showToast('Grupo atualizado com sucesso.');
        }}
      />

      <Modal
        open={deletingGroup !== null}
        title="Excluir grupo"
        onClose={() => setDeletingGroup(null)}
        footer={
          <>
            <Button
              variant="secondary"
              onClick={() => setDeletingGroup(null)}
              disabled={deleteMutation.isPending}
            >
              Cancelar
            </Button>
            <Button
              variant="danger"
              isLoading={deleteMutation.isPending}
              onClick={() => {
                if (!deletingGroup) {
                  return;
                }

                void deleteMutation
                  .mutateAsync(deletingGroup.id)
                  .then(() => {
                    setDeletingGroup(null);
                    showToast('Grupo excluído com sucesso.');
                  })
                  .catch((error: unknown) => {
                    showToast(getErrorMessage(error), 'error');
                  });
              }}
            >
              Confirmar exclusão
            </Button>
          </>
        }
      >
        <p style={{ fontSize: 14 }}>
          Tem certeza que deseja excluir <strong>{deletingGroup?.name}</strong>? Os{' '}
          {deletingGroup?.endpointCount ?? 0} endpoints vinculados serão mantidos sem grupo.
        </p>
      </Modal>
    </section>
  );
}
