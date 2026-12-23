import { Modal } from '../../../components/ui/Modal';
import { Badge } from '../../../components/ui/Badge';
import { getErrorMessage } from '../../../lib/http/errors';
import pageStyles from '../../../styles/page.module.css';
import { useIncidentNotifications } from '../hooks/useNotifications';
import type { NotificationKind, NotificationStatus } from '../api/notificationsApi';

const KIND_LABELS: Record<NotificationKind, string> = {
  Open: 'Abertura',
  Resolution: 'Resolução'
};

const STATUS_LABELS: Record<NotificationStatus, string> = {
  Pending: 'Pendente',
  Sent: 'Enviado',
  Failed: 'Falhou',
  NotSent: 'Não enviado'
};

const STATUS_TONES: Record<NotificationStatus, 'success' | 'danger' | 'info' | 'neutral'> = {
  Pending: 'info',
  Sent: 'success',
  Failed: 'danger',
  NotSent: 'neutral'
};

const REASON_LABELS: Record<string, string> = {
  provider_unavailable: 'WhatsApp indisponível; nova tentativa agendada',
  rejected_by_provider: 'Rejeitado pelo WhatsApp',
  retry_window_expired: 'Tempo de tentativas esgotado',
  provider_disabled: 'Envio por WhatsApp não configurado',
  incident_closed_before_send: 'Incidente encerrado antes do envio',
  user_not_found: 'Usuário não encontrado'
};

interface IncidentNotificationsModalProps {
  open: boolean;
  incidentId: string;
  onClose: () => void;
}

function formatDateTime(value: string): string {
  return new Date(value).toLocaleString('pt-BR');
}

export function IncidentNotificationsModal({ open, incidentId, onClose }: IncidentNotificationsModalProps) {
  const query = useIncidentNotifications(incidentId, open);

  return (
    <Modal open={open} title="Avisos enviados" onClose={onClose}>
      {query.isPending ? (
        <p className={pageStyles.loading}>Carregando avisos...</p>
      ) : query.error ? (
        <div className={pageStyles.errorBox} role="alert">
          <p>{getErrorMessage(query.error)}</p>
          <button type="button" onClick={() => void query.refetch()}>
            Tentar novamente
          </button>
        </div>
      ) : query.data.items.length === 0 ? (
        <p>Nenhum aviso foi gerado para este incidente.</p>
      ) : (
        <div className={pageStyles.tableWrap}>
          <table className={pageStyles.table}>
            <thead>
              <tr>
                <th>Tipo</th>
                <th>Destinatário</th>
                <th>Horário</th>
                <th>Situação</th>
                <th>Observação</th>
              </tr>
            </thead>
            <tbody>
              {query.data.items.map((item) => (
                <tr key={item.id}>
                  <td>{KIND_LABELS[item.kind]}</td>
                  <td>{item.recipientName}</td>
                  <td>{formatDateTime(item.sentAt ?? item.createdAt)}</td>
                  <td>
                    <Badge tone={STATUS_TONES[item.status]}>{STATUS_LABELS[item.status]}</Badge>
                  </td>
                  <td>
                    {item.failureReason
                      ? (REASON_LABELS[item.failureReason] ?? item.failureReason)
                      : item.attempts > 1
                        ? `${item.attempts} tentativas`
                        : '—'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Modal>
  );
}
