# Data Model: Notificações de Incidentes por WhatsApp

Convenções das features anteriores: horários em UTC (`timestamptz`), chaves `uuid` (v7),
`tenant_id` em toda tabela, enums gravados como texto, sem FKs para tabelas de alta escrita
(integridade garantida pela aplicação, como em `endpoint_health` e `check_results`).

## Notification (tabela `notifications`)

Um aviso sobre um incidente para um usuário; também é a linha de outbox.

| Campo | Tipo | Regras |
|-------|------|--------|
| `Id` | uuid | PK |
| `TenantId` | uuid | obrigatório; filtro de isolamento |
| `IncidentId` | uuid | obrigatório |
| `UserId` | uuid | destinatário; obrigatório |
| `Kind` | `Open` \| `Resolution` | obrigatório |
| `Status` | `Pending` \| `Sent` \| `Failed` \| `NotSent` | obrigatório; **token de concorrência** |
| `Attempts` | int | ≥ 0; incrementa a cada tentativa de envio |
| `NextAttemptAtUtc` | timestamptz | quando pode ser (re)publicada; padrão = criação |
| `PublishedAtUtc` | timestamptz? | nulo = ainda não publicada (ou pronta para republicar) |
| `SentAtUtc` | timestamptz? | preenchido em `Sent` |
| `FailureReason` | text? (≤ 40) | código: `provider_unavailable`, `rejected_by_provider`, `retry_window_expired`, `provider_disabled`, `incident_closed_before_send`, `user_not_found`; nulo em `Pending`/`Sent` |
| `CreatedAtUtc` | timestamptz | obrigatório; marca o início da janela de 15 min |

**Índices**: único `(incident_id, user_id, kind)` (idempotência, FR-003); parcial
`(next_attempt_at_utc) WHERE status = 'Pending'` (varredura do publicador);
`(tenant_id, incident_id)` (consulta de histórico).

**Transições**: `Pending → Sent` (envio aceito); `Pending → Failed` (rejeição definitiva ou janela
esgotada); `Pending → NotSent` (envio desativado, incidente já encerrado antes do envio, usuário
inexistente). `Sent`, `Failed` e `NotSent` são terminais; qualquer transição fora de `Pending`
retorna `Result` de falha sem alterar estado.

**Regras de criação** (`NotificationPlanner`, mesma transação do incidente):
- Abertura: uma linha `Open/Pending` por usuário elegível (`incident_alerts_enabled` e endpoint não
  silenciado).
- Encerramento por recuperação ou resolução manual: uma linha `Resolution/Pending` para cada
  usuário cuja linha `Open` do incidente está `Sent`.
- Encerramento por reativação ou exclusão: nenhuma linha.
- Dados do texto (nome do endpoint, início, duração, motivo, resolvedor) são lidos do incidente no
  momento do envio; o texto **não** é guardado.

## NotificationPreference (tabela `notification_preferences`)

| Campo | Tipo | Regras |
|-------|------|--------|
| `UserId` | uuid | PK; um registro por usuário |
| `TenantId` | uuid | obrigatório |
| `IncidentAlertsEnabled` | bool | padrão `true`; ausência de linha equivale a `true` |
| `UpdatedAtUtc` | timestamptz | obrigatório |

## MutedEndpoint (tabela `notification_muted_endpoints`)

| Campo | Tipo | Regras |
|-------|------|--------|
| `UserId` | uuid | PK composta |
| `EndpointId` | uuid | PK composta; deve ser da mesma organização |
| `TenantId` | uuid | obrigatório |
| `CreatedAtUtc` | timestamptz | obrigatório |

Silenciar/reativar é idempotente. Endpoints excluídos não são limpos (inofensivos, e a lista de
preferências filtra endpoints excluídos).

## Entidades existentes usadas

- **Incident** (004): gatilho; `Status`, `StartedAtUtc`, `EndedAtUtc`, `FailureMessage`,
  `ResolvedByUserId` alimentam o texto.
- **User** (002): destinatário; `Name` e `WhatsAppNumber` (lido apenas no envio; nunca exposto nem
  registrado completo).
- **Endpoint** (001): nome do endpoint e escopo do silenciamento.

## Consultas

- **Destinatários elegíveis**: usuários do tenant, `LEFT JOIN notification_preferences`
  (`COALESCE(enabled, true)`), `NOT EXISTS` em `notification_muted_endpoints`.
- **Publicador**: `SELECT … FROM notifications WHERE status = 'Pending' AND next_attempt_at_utc <= now
  AND (published_at_utc IS NULL OR published_at_utc < now − 5 min) ORDER BY created_at_utc LIMIT 100
  FOR UPDATE SKIP LOCKED`.
- **Avisos de um incidente**: por `tenant_id` + `incident_id`, ordenados por `created_at_utc`, com
  nome do usuário.

## DTOs (Application)

| DTO | Campos |
|-----|--------|
| `NotificationPreferencesDto` | `incidentAlertsEnabled`, `mutedEndpointIds[]` |
| `NotificationDto` | `id`, `kind`, `status`, `recipientName`, `createdAt`, `sentAt`, `attempts`, `failureReason` (código) |
| `NotificationListDto` | `items[]` (sem paginação: no máximo 2 por usuário por incidente) |

## Migração

`AddNotifications`: cria as três tabelas e índices. Não há backfill: incidentes abertos antes da
feature não geram aviso de abertura e, por consequência, nem de resolução.
