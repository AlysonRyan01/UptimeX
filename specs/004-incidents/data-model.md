# Data Model: Incidentes de Indisponibilidade

Duas tabelas novas e uma coluna nova no PostgreSQL, todas escopadas por `TenantId`
(= `Organization.Id`). Nenhuma coluna é adicionada a `endpoints`. Convenções das features
anteriores: ids `uuid` v7, horários em `timestamptz` (UTC), enums persistidos como texto (nome),
colunas em snake_case, **sem chaves estrangeiras** (como `check_results` e `endpoint_health`).

## Enums (Domain)

| Enum | Valores |
| --- | --- |
| `IncidentStatus` | `Open`, `ResolvedAutomatically`, `ResolvedManually`, `ClosedByReactivation`, `ClosedByDeletion` |

`Open` é a única situação "aberta"; as outras quatro são "encerradas" (filtro `status=closed`).

## Incident (`incidents`)

| Campo | Tipo | Regras |
| --- | --- | --- |
| `Id` | `uuid` | PK, v7 |
| `TenantId` | `uuid` | obrigatório; filtro de toda consulta |
| `EndpointId` | `uuid` | obrigatório |
| `Status` | texto (≤ 30) | obrigatório; **token de concorrência** do EF (R3) |
| `StartedAtUtc` | `timestamptz` | obrigatório; primeira falha da sequência (R2) |
| `EndedAtUtc` | `timestamptz` | nulo enquanto `Open`; obrigatório e `>= StartedAtUtc` nas demais |
| `FailureMessage` | texto (≤ 200) | nulo permitido; motivo da falha que confirmou o Offline; mensagens fixas da 003, sem URL |
| `Description` | texto (≤ 1000) | nulo permitido; texto simples; obrigatório (1–1000) na resolução manual |
| `ResolvedByUserId` | `uuid` | nulo; preenchido só em `ResolvedManually` |
| `CreatedAtUtc` | `timestamptz` | obrigatório |

Duração (não armazenada): `(EndedAtUtc ?? agora) − StartedAtUtc`. É o tempo decorrido real, mesmo
que o endpoint tenha ficado pausado no meio; só a disponibilidade desconta o tempo pausado.

Restrições e índices:

- `CK_incidents_closed_has_end`: `(status = 'Open') = (ended_at_utc IS NULL)`.
- **`UX_incidents_open_endpoint`**: único em `(endpoint_id) WHERE status = 'Open'` (no máximo um
  aberto por endpoint).
- `IX_incidents_tenant_started`: `(tenant_id, started_at_utc DESC, id DESC)` (lista da organização).
- `IX_incidents_tenant_endpoint_started`: `(tenant_id, endpoint_id, started_at_utc DESC)` (lista do
  endpoint e disponibilidade).
- `IX_incidents_tenant_open`: `(tenant_id, started_at_utc DESC) WHERE status = 'Open'` (filtro de
  abertos).

### Transições (domínio — `Incident`)

| De | Método | Para | Observações |
| --- | --- | --- | --- |
| — | `Incident.Open(tenant, endpoint, startedAt, failureMessage, now)` | `Open` | Chamado no `RunCheckHandler` quando o estado passa a Offline |
| `Open` | `ResolveAutomatically(now)` | `ResolvedAutomatically` | Estado passa de Offline a Online |
| `Open` | `ResolveManually(description, userId, now)` | `ResolvedManually` | Descrição obrigatória 1–1000; `Result` com `Conflict incident_already_closed` se já encerrado |
| `Open` | `CloseByReactivation(now)` | `ClosedByReactivation` | Endpoint pausado é reativado |
| `Open` | `CloseByDeletion(now)` | `ClosedByDeletion` | Endpoint é excluído |
| qualquer | `UpdateDescription(description)` | (inalterada) | 1–1000; não toca início, fim, situação nem autor |

Qualquer método de encerramento chamado sobre um incidente já encerrado devolve falha
(`incident_already_closed`) sem alterar estado. Não há reabertura: um novo Offline depois de um
Online abre outro incidente (FR-010, FR-005).

### Regras de consistência

- Abrir: `previousState != Offline && health.State == Offline`. Fechar: `previousState == Offline &&
  health.State == Online`. Offline → Aguardando (reativação) fecha como `ClosedByReactivation`.
- Resolução manual com o endpoint ainda Offline não reabre nada: o estado continua Offline sem
  transição, então a regra de abertura não dispara (FR-010).
- Endpoint pausado com incidente aberto: a leitura calcula `monitoringPaused = Open && endpoint
  inativo`; não existe coluna.

## EndpointPause (`endpoint_pauses`)

| Campo | Tipo | Regras |
| --- | --- | --- |
| `Id` | `uuid` | PK, v7 |
| `TenantId` | `uuid` | obrigatório |
| `EndpointId` | `uuid` | obrigatório |
| `StartedAtUtc` | `timestamptz` | obrigatório |
| `EndedAtUtc` | `timestamptz` | nulo enquanto pausado; `>= StartedAtUtc` |

- Índice único parcial `UX_endpoint_pauses_open` em `(endpoint_id) WHERE ended_at_utc IS NULL`
  (no máximo uma pausa aberta) e índice `(tenant_id, endpoint_id, started_at_utc)`.
- Escrita: `SetEndpointStatusHandler` (desativar → `EndpointPause.Start`; reativar →
  `EndpointPause.End` na pausa aberta) e `CreateEndpointHandler` (criado inativo → pausa desde a
  criação). Excluir não encerra a pausa: o período monitorado termina em `endpoints.deleted_at_utc`.

## EndpointHealth (alteração da feature 003)

| Campo novo | Tipo | Regras |
| --- | --- | --- |
| `FailureStreakStartedAtUtc` | `timestamptz` nulo | `RecordResult`: em falha com `ConsecutiveFailures` indo de 0 para 1, recebe `result.StartedAtUtc`; em sucesso é limpo. `Reset` limpa |

## Relacionamentos

- `incidents.endpoint_id` e `endpoint_pauses.endpoint_id` referenciam `endpoints.id` apenas
  logicamente (sem FK). Excluir um endpoint (soft delete) não apaga incidentes nem pausas.
- `incidents.tenant_id` = `endpoints.tenant_id`; o handler sempre carrega o endpoint pelo tenant do
  usuário antes de qualquer escrita relacionada.
- `incidents.resolved_by_user_id` referencia `users.id` logicamente; o nome é lido por `JOIN`.

## Operações transacionais

| Operação | Escritas na mesma unidade de trabalho |
| --- | --- |
| Verificação conclui e estado passa a Offline | `check_results` (insert), `endpoint_health` (update), `incidents` (insert `Open`) |
| Verificação conclui e estado passa a Online | `check_results`, `endpoint_health`, `incidents` (update `ResolvedAutomatically`) |
| Resolver manualmente | `incidents` (update; falha por conflito se já encerrado) |
| Atualizar descrição | `incidents` (update de `description`) |
| Desativar endpoint | `endpoints` (update), `endpoint_pauses` (insert) |
| Reativar endpoint | `endpoints`, `endpoint_health` (reset), `endpoint_pauses` (update), `incidents` (update `ClosedByReactivation`, se aberto) |
| Excluir endpoint | `endpoints` (soft delete), `incidents` (update `ClosedByDeletion`, se aberto) |
| Criar endpoint inativo | `endpoints` (insert), `endpoint_pauses` (insert) |

## Consultas de leitura

- **Lista de incidentes**: `incidents i JOIN endpoints e` (nome, ativo) `LEFT JOIN users u`
  (autor), sempre `i.tenant_id = @tenant`; filtros opcionais por `endpoint_id`, `status`
  (`Open`/`<> Open`) e interseção com o período (`i.started_at_utc <= @to AND (i.ended_at_utc IS
  NULL OR i.ended_at_utc >= @from)`); ordenação `started_at_utc DESC, id DESC`; total em consulta
  separada.
- **Disponibilidade por endpoint**: SQL com `tstzrange` (R5), uma linha por endpoint com
  `monitored_seconds`, `downtime_seconds` e `incident_count`; a organização agrega essas linhas
  (média simples dos percentuais dos endpoints com `monitored_seconds > 0`, soma dos incidentes e
  do tempo indisponível).

## Política (configuração)

Nenhum parâmetro novo em `Monitoring`: limites de descrição (1000), de período (366 dias) e de
paginação (100) são constantes de domínio/validação. Retenção de incidentes: indeterminada, sem
job de limpeza.

## DTOs (Application → resposta HTTP)

| DTO | Campos |
| --- | --- |
| `IncidentDto` | `id`, `endpointId`, `endpointName`, `status`, `startedAt`, `endedAt`, `durationSeconds`, `isOngoing`, `monitoringPaused`, `failureMessage`, `description`, `resolvedBy` (`{ id, name }` ou nulo) |
| `IncidentPageDto` | `items`, `page`, `pageSize`, `totalCount` |
| `AvailabilityDto` | `from`, `to`, `availabilityPercent` (nulo = sem dados), `incidentCount`, `downtimeSeconds`, `monitoredSeconds`, `endpointsConsidered` (apenas organização) |
