---
description: "Task list for Notificações de Incidentes por WhatsApp implementation"
---

# Tasks: Notificações de Incidentes por WhatsApp

**Input**: Design documents from `/specs/005-notifications/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/openapi.yaml, quickstart.md, `.specify/memory/constitution.md`

**Tests**: Obrigatórios pela constituição (Princípio V). Escrever os testes primeiro e confirmar que falham antes da implementação correspondente.

**Organization**: Tarefas agrupadas por user story. Campos e restrições canônicas vivem em `data-model.md`; as tarefas citam `data-model.md` e `Entity.field` em vez de duplicar regras. Na fase Foundational as entidades nascem apenas com o formato dos dados persistidos; o comportamento (regras e `Result`) entra na história que o consome, depois dos testes. Os caminhos de `tests/` abaixo omitem o prefixo do projeto: `Domain/` = `tests/UptimeX.Domain.Tests/`, `Application/` = `tests/UptimeX.Application.Tests/`, `Api/` = `tests/UptimeX.Api.IntegrationTests/`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: `US1`..`US5`, conforme spec.md
- Todas as tarefas incluem caminhos de arquivo exatos

## Path Conventions

- **Backend**: `src/`, `tests/` (seis projetos, sem projetos novos)
- **Frontend**: `frontend/src/`
- **Documentação**: `specs/005-notifications/`

**Ordem das fases**: US1 (P1, abertura ponta a ponta) → US2 (P1, resolução) → US3 (P2, preferências) → US4 (P2, confiabilidade) → US5 (P3, histórico). A US1 entrega todo o encanamento (planner, outbox, job, fila, consumidor, remetente); a US2 acrescenta a resolução; a US3 expõe as preferências já respeitadas pelo planner; a US4 endurece as falhas (tentativas, janela de 15 min, reinício, duas instâncias).

---

## Phase 1: Setup

**Purpose**: Dependências, configuração, infraestrutura de teste e tipos do frontend.

- [X] T001 [P] Add `RabbitMQ.Client` to `src/UptimeX.Infrastructure/UptimeX.Infrastructure.csproj` and `Testcontainers.RabbitMq` to `tests/UptimeX.Api.IntegrationTests/UptimeX.Api.IntegrationTests.csproj`; add service `rabbitmq` (image `rabbitmq:3.13-management-alpine`, healthcheck, profile `full`, named volume) to `docker-compose.yml` and make `api` depend on it with `RabbitMq__Host`, `RabbitMq__User`, `RabbitMq__Password` and `Notifications__Enabled` environment entries
- [X] T002 [P] Add sections `RabbitMq` (`Host`, `Port`, `User`, `Password`, `Queue` = `uptimex.notifications`) and `Notifications` (`Enabled`, `PublishIntervalSeconds` = 2, `RetryWindowMinutes` = 15, `MaxBackoffSeconds` = 300, `RepublishAfterMinutes` = 5) to `src/UptimeX.Api/appsettings.json` and `appsettings.Development.json`, with the matching `RabbitMqOptions` and `NotificationOptions` classes in `src/UptimeX.Infrastructure/Notifications/` (values per R5 and R7 in `research.md`)
- [X] T003 [P] Create `Api/Infrastructure/RabbitMqFixture.cs` (xUnit collection fixture starting one RabbitMQ Testcontainer and exposing host/port/credentials) and `Api/Notifications/FakeWhatsAppSender.cs` (implements `IWhatsAppSender`; records `(number, text)` calls, supports scripted results `Sent`/`Transient`/`Rejected` per call and an artificial delay)
- [X] T004 Extend `Api/Monitoring/MonitoringTestHost.cs`: optional `RabbitMqFixture` parameter that enables the notification pipeline (`Notifications:Enabled=true`, RabbitMQ settings, `FakeWhatsAppSender` registered in place of the Evolution sender, short publish interval) plus helpers `CreateUserAsync(tenantId, name, whatsApp)`, `GetNotificationsAsync(incidentId)`, `CountNotificationsAsync(incidentId, kind?, status?)` reading `notifications` via SQL, and `WaitForNotificationsAsync(...)` that polls until a status condition holds or times out
- [X] T005 [P] Add the types of `contracts/openapi.yaml` (`NotificationKind`, `NotificationStatus`, `Notification`, `NotificationList`, `NotificationPreferences`) as TypeScript types in `frontend/src/features/notifications/api/notificationsApi.ts` (types only; functions arrive in the stories)

---

## Phase 2: Foundational (bloqueia todas as histórias)

**Purpose**: Formato dos dados, fronteiras de infraestrutura, repositórios e migração.

**⚠️ CRITICAL**: Nenhuma história começa antes desta fase.

- [X] T006 [P] Create enums `NotificationKind` and `NotificationStatus` in `src/UptimeX.Domain/Enums/` with the values of `Notification.Kind` and `Notification.Status` in `data-model.md`
- [X] T007 [P] Create entity shape `Notification` in `src/UptimeX.Domain/Entities/Notification.cs`: sealed class, private constructor and private setters for every field of `data-model.md` (`Notification.Id`, `Notification.TenantId`, `Notification.IncidentId`, `Notification.UserId`, `Notification.Kind`, `Notification.Status`, `Notification.Attempts`, `Notification.NextAttemptAtUtc`, `Notification.PublishedAtUtc`, `Notification.SentAtUtc`, `Notification.FailureReason`, `Notification.CreatedAtUtc`) and public constants for the failure reason codes listed in `Notification.FailureReason`; no behavior yet
- [X] T008 [P] Create entity shapes `NotificationPreference` and `MutedEndpoint` in `src/UptimeX.Domain/Entities/` with the fields of `data-model.md` (`NotificationPreference.UserId`, `NotificationPreference.TenantId`, `NotificationPreference.IncidentAlertsEnabled`, `NotificationPreference.UpdatedAtUtc`, `MutedEndpoint.UserId`, `MutedEndpoint.EndpointId`, `MutedEndpoint.TenantId`, `MutedEndpoint.CreatedAtUtc`); no behavior yet
- [X] T009 Create `INotificationRepository` and `INotificationPreferenceRepository` in `src/UptimeX.Domain/Repositories/`: `INotificationRepository` with `Add`, `GetByIdAsync(id)` (tracked, no tenant filter: the consumer works from the queue), `GetEligibleRecipientIdsAsync(tenantId, endpointId)`, `GetSentOpenRecipientIdsAsync(tenantId, incidentId)`, `ClaimPublishableAsync(now, republishBefore, limit)` and `ListByIncidentAsync(tenantId, incidentId)` returning `NotificationView` (notification + recipient name); `INotificationPreferenceRepository` with `GetAsync(tenantId, userId)`, `AddPreference`, `GetMutedEndpointIdsAsync(tenantId, userId)`, `GetMutedAsync(tenantId, userId, endpointId)`, `AddMuted`, `RemoveMuted`; declare `NotificationView` in the same file
- [X] T010 [P] Create `INotificationQueue` (`PublishAsync(Guid notificationId)`) and `IWhatsAppSender` (`SendAsync(number, text, ct)` returning enum `WhatsAppSendResult` { `Sent`, `Transient`, `Rejected` }) in `src/UptimeX.Application/Abstractions/`, and `NotificationSettings` (retry window, backoff cap, republish age) in `src/UptimeX.Application/Notifications/NotificationSettings.cs`
- [X] T011 [P] Create `NotificationConfiguration` in `src/UptimeX.Infrastructure/Persistence/Configurations/NotificationConfiguration.cs`: table `notifications`, snake_case columns, enums as text, `Notification.Status` as concurrency token (technique of `RefreshTokenConfiguration`), length per `Notification.FailureReason`, unique index on `(incident_id, user_id, kind)`, partial index on `next_attempt_at_utc` where `status = 'Pending'` and index `(tenant_id, incident_id)` from `data-model.md`; and `NotificationPreferenceConfiguration`/`MutedEndpointConfiguration` for `notification_preferences` and `notification_muted_endpoints` (primary keys per `NotificationPreference.UserId` and `MutedEndpoint.UserId`/`MutedEndpoint.EndpointId`, no foreign keys)
- [X] T012 Add `DbSet<Notification>`, `DbSet<NotificationPreference>` and `DbSet<MutedEndpoint>` to `src/UptimeX.Infrastructure/Persistence/AppDbContext.cs`; implement the basic parts of `NotificationRepository` and `NotificationPreferenceRepository` in `src/UptimeX.Infrastructure/Persistence/Repositories/` (`Add`, `GetByIdAsync`, preference and mute operations, `ListByIncidentAsync`; `GetEligibleRecipientIdsAsync`, `GetSentOpenRecipientIdsAsync` and `ClaimPublishableAsync` arrive in US1/US2 and throw `NotImplementedException` until then) and register both in `src/UptimeX.Infrastructure/DependencyInjection.cs`
- [X] T013 Generate migration `AddNotifications` with `dotnet ef migrations add AddNotifications` in `src/UptimeX.Infrastructure/Persistence/Migrations/`; review the script (three tables, indexes, no foreign keys, no backfill per "Migração" in `data-model.md`)
- [X] T014 [P] Add `InMemoryNotificationRepository`, `InMemoryNotificationPreferenceRepository`, `FakeWhatsAppSender` and `FakeNotificationQueue` to `tests/UptimeX.Application.Tests/Fakes/Fakes.cs` (path `Application/Fakes/Fakes.cs`) with tenant filtering, the `(incident, user, kind)` uniqueness rule, configurable recipients and scripted sender results

**Checkpoint**: banco, fronteiras e repositórios básicos prontos; a solução compila.

---

## Phase 3: User Story 1 - Ser avisado quando um endpoint cai (Priority: P1) 🎯 MVP

**Goal**: Abrir um incidente gera exatamente um aviso de abertura por usuário elegível, entregue pelo caminho outbox → RabbitMQ → WhatsApp.

**Independent Test**: derrubar um endpoint até o incidente abrir e conferir uma mensagem de abertura por usuário da organização (nome, início e motivo), nenhuma repetição e nenhuma mensagem para outra organização (`quickstart.md` cenários 1 e 2).

### Tests for User Story 1 ⚠️

- [X] T015 [P] [US1] Create `Domain/Entities/NotificationDomainTests.cs`: `Notification.Create` starts `Pending` with zero attempts and `NextAttemptAtUtc` = creation; `MarkSent`, `MarkFailed(reason)`, `MarkNotSent(reason)` and `ScheduleRetry(now, delay)` change state as in "Transições" of `data-model.md`; any transition from a terminal state returns a failed `Result` without changing the entity
- [X] T016 [P] [US1] Create `Application/Notifications/NotificationPlannerTests.cs` (opening): one `Open` row per eligible user of the endpoint's organization; users with alerts disabled or the endpoint muted get none; users of another organization get none; no recipients → no rows; planning twice for the same incident leaves one row per user
- [X] T017 [P] [US1] Create `Application/Notifications/MessageBuilderTests.cs` (opening text): contains endpoint name, start time in America/Sao_Paulo and failure reason; never contains the endpoint URL; name truncated to 80 and total to 600 characters; line breaks in variable parts replaced by spaces
- [X] T018 [P] [US1] Create `Application/Notifications/NotificationDeliveryTests.cs` (opening): sends once and marks `Sent`; a non-`Pending` row is ignored; incident already closed before sending → `NotSent` with `incident_closed_before_send` and no message; Evolution disabled → `NotSent` with `provider_disabled`; missing user → `NotSent` with `user_not_found`
- [X] T019 [P] [US1] Create `Application/Notifications/RunCheckNotificationTests.cs`: opening an incident through `RunCheckHandler` plans notifications in the same unit of work (one `SaveChanges`); a discarded check (concurrency/unique conflict) plans nothing; no notification work happens when there are no recipients
- [X] T020 [P] [US1] Create `Api/Notifications/OpenAlertFlowTests.cs` using RabbitMQ: users A and B in tenant 1 and C in tenant 2, endpoint failing until the incident opens → `FakeWhatsAppSender` receives exactly two messages (A and B) with endpoint name, start and reason and no URL; more failing checks send nothing new; a second outage sends two new messages; C receives nothing; rows end `Sent`

### Implementation for User Story 1

- [X] T021 [US1] Implement `Notification` behavior in `src/UptimeX.Domain/Entities/Notification.cs`: `Create(tenantId, incidentId, userId, kind, now)`, `MarkSent(now)`, `MarkFailed(reason)`, `MarkNotSent(reason)`, `ScheduleRetry(now, delay)` returning `Result` and following the `Notification.Status`, `Notification.Attempts`, `Notification.NextAttemptAtUtc`, `Notification.PublishedAtUtc`, `Notification.SentAtUtc` and `Notification.FailureReason` rules in `data-model.md`
- [X] T022 [US1] Implement `NotificationRepository.GetEligibleRecipientIdsAsync` in `src/UptimeX.Infrastructure/Persistence/Repositories/NotificationRepository.cs` (users of the tenant, `LEFT JOIN` preferences with `COALESCE(IncidentAlertsEnabled, true)`, `NOT EXISTS` in muted endpoints; one query) and `ClaimPublishableAsync` with `FOR UPDATE SKIP LOCKED` per "Consultas" in `data-model.md` (parameterized raw SQL, tenant-agnostic by design)
- [X] T023 [US1] Implement `NotificationPlanner.OnIncidentOpened(incident, now)` in `src/UptimeX.Application/Notifications/NotificationPlanner.cs` (sealed concrete class; asks the repository for eligible recipients and adds one `Open` notification per user; logs `NotificationPlanned` with counts only) and register it in `src/UptimeX.Application/DependencyInjection.cs`
- [X] T024 [US1] Implement `MessageBuilder` (opening text) in `src/UptimeX.Application/Notifications/MessageBuilder.cs` following R6 in `research.md`
- [X] T025 [US1] Implement `NotificationDelivery.DeliverAsync(notificationId)` (opening path, happy and `NotSent` paths) in `src/UptimeX.Application/Notifications/NotificationDelivery.cs`: load the notification, skip if not `Pending`, check incident/user/provider state, send through `IWhatsAppSender`, save once, log `NotificationSent`/`NotificationNotSent` with ids and codes only; register it in DI
- [X] T026 [US1] Implement `EvolutionWhatsAppSender` in `src/UptimeX.Infrastructure/Notifications/EvolutionWhatsAppSender.cs` reusing `EvolutionApiClient`: success → `Sent`; timeout, network error, 408/429/5xx → `Transient`; other 4xx → `Rejected`; never logs number, text or key
- [X] T027 [US1] Implement `RabbitMqNotificationQueue` (durable queue `uptimex.notifications`, persistent messages, publisher confirms) and `NotificationConsumerService` (`BackgroundService`, small prefetch, ack only after `NotificationDelivery` finishes) in `src/UptimeX.Infrastructure/Notifications/`, with `NotificationPublisher` in `src/UptimeX.Application/Notifications/NotificationPublisher.cs` (claims publishable rows, publishes, marks `PublishedAtUtc`, one `SaveChanges`)
- [X] T028 [US1] Create Quartz job `PublishNotificationsJob` in `src/UptimeX.Infrastructure/Monitoring/Jobs/PublishNotificationsJob.cs` (`[DisallowConcurrentExecution]`, interval `Notifications:PublishIntervalSeconds`, errors logged as `PublishError (type)` and never thrown) and register queue, consumer, job and sender in `src/UptimeX.Infrastructure/DependencyInjection.cs` under `Notifications:Enabled` (a single `AddQuartz` configuration shared with monitoring); outside Development, enabling is mandatory and a missing `RabbitMq`/`Evolution` setting fails startup with a clear message
- [X] T029 [US1] Update `RunCheckHandler` in `src/UptimeX.Application/Monitoring/Commands/RunCheck/RunCheckHandler.cs` to call `NotificationPlanner.OnIncidentOpened` right after `Incident.Open` and before the single `SaveChangesAsync`; update every test that constructs `RunCheckHandler` (`Application/Monitoring/MonitoringHandlerTests.cs`, `Application/Incidents/IncidentLifecycleHandlerTests.cs`)

**Checkpoint**: US1 funcional e testável sozinha (abertura de ponta a ponta com RabbitMQ real).

---

## Phase 4: User Story 2 - Ser avisado quando o problema acaba (Priority: P1)

**Goal**: Recuperação automática ou resolução manual gera um aviso de resolução apenas para quem recebeu a abertura; reativação e exclusão não geram aviso.

**Independent Test**: com incidente aberto e avisado, religar o destino (ou resolver manualmente) e conferir uma mensagem de resolução por usuário avisado (`quickstart.md` cenários 3 e 4).

### Tests for User Story 2 ⚠️

- [X] T030 [P] [US2] Extend `Application/Notifications/NotificationPlannerTests.cs` (resolution): `Resolution` rows only for users whose `Open` row is `Sent`; none for `Pending`, `Failed` or `NotSent` openings; none when nobody was notified
- [X] T031 [P] [US2] Extend `Application/Notifications/MessageBuilderTests.cs` (resolution text): automatic resolution has endpoint name and total duration; manual resolution adds the resolver's name and the sentence that the incident has a description, and never contains the description text
- [X] T032 [P] [US2] Extend `Application/Notifications/NotificationDeliveryTests.cs`: after marking an `Open` row `Sent`, if the incident closed in the meantime (recovery or manual) the delivery plans the `Resolution` row; if it closed by reactivation or deletion it plans nothing
- [X] T033 [P] [US2] Extend `Application/Incidents/ResolveIncidentHandlerTests.cs` and `Application/Incidents/EndpointLifecycleIncidentTests.cs`: manual resolution plans resolution notifications in the same unit of work; reactivation and deletion plan none
- [X] T034 [P] [US2] Create `Api/Notifications/ResolutionFlowTests.cs` using RabbitMQ: automatic recovery sends one resolution message per notified user with the duration; manual resolution with a description sends the resolver's name and no description text; reactivation and deletion send nothing; a user whose opening failed gets no resolution; for a fast open→close the opening message is sent before the resolution

### Implementation for User Story 2

- [X] T035 [US2] Implement `NotificationRepository.GetSentOpenRecipientIdsAsync` in `src/UptimeX.Infrastructure/Persistence/Repositories/NotificationRepository.cs` and `NotificationPlanner.OnIncidentResolved(incident, now)` in `src/UptimeX.Application/Notifications/NotificationPlanner.cs` (adds `Resolution` rows for those users; no-op for incidents closed by reactivation or deletion)
- [X] T036 [US2] Extend `MessageBuilder` (resolution text) and `NotificationDelivery` (resolution sending; after saving an `Open` as `Sent`, re-read the incident and call `OnIncidentResolved` if it closed by recovery or manual resolution, per R4 in `research.md`) in `src/UptimeX.Application/Notifications/`
- [X] T037 [US2] Call `NotificationPlanner.OnIncidentResolved` from the recovery branch of `RunCheckHandler` (`src/UptimeX.Application/Monitoring/Commands/RunCheck/RunCheckHandler.cs`) and from `ResolveIncidentHandler` (`src/UptimeX.Application/Incidents/Commands/ResolveIncident/ResolveIncidentHandler.cs`) before their single `SaveChangesAsync`; keep `SetEndpointStatusHandler` and `DeleteEndpointHandler` unchanged; update the tests that construct these handlers

**Checkpoint**: US1 e US2 completas (todas as histórias P1).

---

## Phase 5: User Story 3 - Escolher quais avisos receber (Priority: P2)

**Goal**: Cada usuário liga/desliga os próprios avisos e silencia endpoints; o planner já respeita as preferências.

**Independent Test**: desligar os avisos de um usuário, silenciar um endpoint para outro e derrubar ambos; conferir quem recebeu o quê (`quickstart.md` cenário 5).

### Tests for User Story 3 ⚠️

- [X] T038 [P] [US3] Create `Application/Notifications/PreferencesHandlerTests.cs`: default preferences (enabled, nothing muted) without a stored row; update creates then updates the row; mute and unmute are idempotent; muting an endpoint of another organization, an unknown one or a deleted one is `NotFound`; validation requires `incidentAlertsEnabled`
- [X] T039 [P] [US3] Create `Api/Notifications/PreferencesTests.cs`: GET defaults, PUT update, PUT/DELETE muted endpoint (204 twice), 404 for foreign and unknown endpoint, 400 with field error for a missing flag; a user with alerts disabled and a user with the endpoint muted receive nothing while the others do; changing a preference after the opening message does not remove the resolution message; a user only changes their own preferences (a second user's preferences are unchanged)
- [X] T040 [P] [US3] Create frontend tests `frontend/src/features/notifications/pages/NotificationPreferencesPage.test.tsx` and `frontend/src/features/notifications/components/MuteEndpointButton.test.tsx`: toggle sends the update, list of endpoints with "Silenciar"/"Reativar avisos", error and loading states, button on the endpoint details page toggles mute

### Implementation for User Story 3

- [X] T041 [US3] Implement behavior of `NotificationPreference` (`Create`, `SetIncidentAlerts(enabled, now)`) and `MutedEndpoint.Create` in `src/UptimeX.Domain/Entities/` per `NotificationPreference.IncidentAlertsEnabled`, `NotificationPreference.UpdatedAtUtc` and `MutedEndpoint.CreatedAtUtc` in `data-model.md`
- [X] T042 [US3] Implement `GetPreferencesHandler`, `UpdatePreferencesCommand`/validator/handler and `SetEndpointMutedHandler` (mute and unmute, endpoint looked up through `IEndpointRepository` with the tenant filter, `Result` `NotFound` otherwise) in `src/UptimeX.Application/Notifications/Queries/GetPreferences/` and `src/UptimeX.Application/Notifications/Commands/`, returning `NotificationPreferencesDto`, and register them in `src/UptimeX.Application/DependencyInjection.cs`
- [X] T043 [US3] Create `src/UptimeX.Api/Controllers/NotificationsController.cs` (`GET`/`PUT /api/v1/notifications/preferences`, `PUT`/`DELETE /api/v1/notifications/preferences/muted-endpoints/{endpointId}`) and the request `UpdatePreferencesRequest` in `src/UptimeX.Api/Contracts/Notifications/`; always scoped to `ICurrentUser.UserId`
- [X] T044 [P] [US3] Add `getNotificationPreferences`, `updateNotificationPreferences`, `muteEndpoint`, `unmuteEndpoint` to `frontend/src/features/notifications/api/notificationsApi.ts`, query keys and hooks `useNotificationPreferences`, `useUpdatePreferences`, `useSetEndpointMuted` in `frontend/src/features/notifications/hooks/useNotifications.ts` (polling 15 s, invalidation on mutation) and default MSW handlers in `frontend/src/test/handlers.ts`
- [X] T045 [US3] Create `NotificationPreferencesPage` and `MuteEndpointButton` in `frontend/src/features/notifications/` (page with the alerts switch and the endpoint list using `useEndpoints`; button on `frontend/src/features/endpoints/pages/EndpointDetailsPage.tsx`), route `/notifications` in `frontend/src/app/router.tsx` and nav link "Notificações" in `frontend/src/app/App.tsx`

**Checkpoint**: US1–US3 completas.

---

## Phase 6: User Story 4 - Envio confiável que não atrapalha o monitoramento (Priority: P2)

**Goal**: Novas tentativas dentro de 15 minutos, falha definitiva registrada, nenhuma duplicata com reinício ou duas instâncias e nenhum impacto nas verificações.

**Independent Test**: simular o WhatsApp instável, reiniciar entre a abertura e o envio e rodar duas instâncias; conferir uma mensagem por usuário e incidentes sempre registrados (`quickstart.md` cenários 6 a 8).

### Tests for User Story 4 ⚠️

- [X] T046 [P] [US4] Extend `Application/Notifications/NotificationDeliveryTests.cs`: `Transient` → `Attempts` + 1, `NextAttemptAtUtc` with backoff `30 s × 2^(n−1)` capped at 5 min and `PublishedAtUtc` cleared; at or after `CreatedAtUtc` + 15 min → `Failed` with `retry_window_expired`; `Rejected` → `Failed` immediately with `rejected_by_provider`; a concurrency conflict on save is swallowed and the message acked without sending twice
- [X] T047 [P] [US4] Create `Application/Notifications/NotificationPublisherTests.cs`: publishes only `Pending` rows due now, marks `PublishedAtUtc`, republishes rows published more than 5 minutes ago and still `Pending`, ignores rows with a future `NextAttemptAtUtc`, leaves rows untouched when the queue throws
- [X] T048 [P] [US4] Create `Api/Notifications/ReliabilityTests.cs` using RabbitMQ: sender fails twice then succeeds → one message and `attempts` > 1; sender down past the window (clock advanced) → `Failed`/`retry_window_expired` and no further attempts; rejection → `Failed` at once; pending rows survive a restart (second factory over the same database) and are delivered once; two instances running over the same database deliver one message per user; RabbitMQ stopped → checks and incidents keep being recorded and pending rows are delivered when it returns; a slow sender does not slow the check cycle (SC-003: cycle time with a 5 s sender delay within 5% of the baseline); an opening still `Pending` when the incident closes ends `NotSent` with no messages

### Implementation for User Story 4

- [X] T049 [US4] Implement retry, backoff and window logic in `NotificationDelivery` (`src/UptimeX.Application/Notifications/NotificationDelivery.cs`) using `NotificationSettings` and the `Notification.ScheduleRetry`/`MarkFailed` transitions; handle `ConcurrencyConflictException` as "someone else handled it"; log `NotificationRetry` and `NotificationFailed` with ids, attempt and code only
- [X] T050 [US4] Make the consumer and publisher resilient in `src/UptimeX.Infrastructure/Notifications/NotificationConsumerService.cs` and `RabbitMqNotificationQueue.cs`: reconnect with backoff when the broker is unavailable, never crash the host, nack-requeue unexpected exceptions after logging the exception type, and let `PublishNotificationsJob` skip a cycle (rows stay `Pending`) when publishing fails
- [X] T051 [US4] Validate the republish rule in `NotificationRepository.ClaimPublishableAsync` (`src/UptimeX.Infrastructure/Persistence/Repositories/NotificationRepository.cs`): due rows (`Notification.NextAttemptAtUtc` ≤ now) that are unpublished or published more than `Notifications:RepublishAfterMinutes` ago, ordered by `Notification.CreatedAtUtc`, `LIMIT` 100, `SKIP LOCKED`; add the integration assertion to `Api/Notifications/ReliabilityTests.cs`

**Checkpoint**: US1–US4 completas.

---

## Phase 7: User Story 5 - Consultar os avisos enviados de um incidente (Priority: P3)

**Goal**: O usuário vê, por incidente, para quem os avisos foram, o tipo, o horário e o resultado.

**Independent Test**: abrir e fechar um incidente com um envio falho e conferir o histórico (`quickstart.md` cenários 1 e 9).

### Tests for User Story 5 ⚠️

- [X] T052 [P] [US5] Create `Application/Notifications/ListIncidentNotificationsHandlerTests.cs`: items ordered by `Notification.CreatedAtUtc` with recipient name, kind, status, attempts and failure reason code; `NotFound` for an incident of another organization and for an unknown one (identical error); the DTO never carries a phone number
- [X] T053 [P] [US5] Create `Api/Notifications/IncidentNotificationsTests.cs`: list shape per `contracts/openapi.yaml`, a failed delivery shows `Failed` with its reason code, no phone number anywhere in the payload, a second organization gets the same 404 as for an unknown id
- [X] T054 [P] [US5] Create frontend test `frontend/src/features/notifications/components/IncidentNotificationsModal.test.tsx`: lists notifications with kind, recipient, time, status and reason in PT-BR; empty, loading, error with retry and 404 states

### Implementation for User Story 5

- [X] T055 [US5] Implement `NotificationDto`/`NotificationListDto` in `src/UptimeX.Application/Notifications/Dtos/NotificationDtos.cs` per the DTO table in `data-model.md`, `ListIncidentNotificationsHandler` in `src/UptimeX.Application/Notifications/Queries/ListIncidentNotifications/` (incident looked up through `IIncidentRepository` with the tenant filter, `NotFound` otherwise) with its DI registration, the `NotificationRepository.ListByIncidentAsync` join with users for the recipient name, and route `GET /api/v1/incidents/{id:guid}/notifications` in `src/UptimeX.Api/Controllers/IncidentsController.cs`
- [X] T056 [US5] Add `listIncidentNotifications`, hook `useIncidentNotifications` and `IncidentNotificationsModal` in `frontend/src/features/notifications/`, wire the "Avisos enviados" button into `frontend/src/features/incidents/components/IncidentActions.tsx` and add the default MSW handler in `frontend/src/test/handlers.ts`

**Checkpoint**: todas as histórias completas.

---

## Phase 8: Polish & Cross-Cutting

- [X] T057 [P] Create `Api/Contracts/NotificationsOpenApiContractTests.cs` comparing routes, methods, parameters and response schemas of the running API with `specs/005-notifications/contracts/openapi.yaml`, and exclude the new paths (`/api/v1/notifications/`, `/incidents/{id}/notifications`) from the 001 path count in `Api/Contracts/OpenApiContractTests.cs`
- [X] T058 [P] Create `Api/Notifications/NotificationLogHygieneTests.cs` (Serilog sink as in `IncidentLogHygieneTests`): events `NotificationPlanned`, `NotificationPublished`, `NotificationSent`, `NotificationRetry`, `NotificationFailed` and `NotificationNotSent` exist and no log or `notifications` row contains the WhatsApp number, the endpoint URL, the endpoint name, the message text, the incident description or the Evolution key (SC-007)
- [X] T059 [P] Create `Api/Notifications/NotificationPerformanceTests.cs`: one incident with 1,000 eligible users processed (all rows terminal) within 5 minutes using the fake sender (SC-008) and the publisher claim query answering in well under 100 ms with 100,000 historic rows
- [X] T060 [P] Document notifications briefly in `README.md` (statuses, 15-minute window, preferences, RabbitMQ service, `Notifications__Enabled`, `RabbitMq__*` and `Evolution__*` variables, note that T066 of spec 002 must be validated before release)
- [X] T061 Run `dotnet build UptimeX.sln` and `dotnet test` for `tests/UptimeX.Domain.Tests`, `tests/UptimeX.Application.Tests` and `tests/UptimeX.Api.IntegrationTests` (one project per command), then `cd frontend && npm test -- --run && npx tsc --noEmit && npm run build`; fix every failure
- [X] T062 Run the manual scenarios of `specs/005-notifications/quickstart.md` against `docker compose --profile full up -d --build` (and, if an Evolution instance is available, the `whatsapp` profile for one real delivery) and append a "Resultados da validação" section to `quickstart.md`; stop only the stack started here with `docker compose --profile full down`

---

## Dependencies & Execution Order

- **Setup (T001–T005)** → **Foundational (T006–T014)** → histórias. T003/T004 só são necessárias para os testes de integração; os testes de Domain/Application podem começar após T014.
- **US1 (T015–T029)** primeiro: entrega todo o encanamento. **US2 (T030–T037)** depende da US1 (planner, entrega, fila).
- **US3 (T038–T045)** depende da US1 (o planner já filtra por preferências; a US3 expõe e testa). Pode andar em paralelo com a US2 após T029.
- **US4 (T046–T051)** depende da US1 (endurece o caminho de entrega); os testes de reinício e duas instâncias também esperam a US2 para validar a resolução.
- **US5 (T052–T056)** depende da Foundational e de linhas gravadas pela US1; pode andar em paralelo com a US3 e a US4.
- **Polish (T057–T062)** por último; T057–T060 em paralelo.

### Within each story

Testes primeiro (devem falhar) → entidades/regras → repositórios → handlers → controllers → frontend. Tarefas que tocam o mesmo arquivo (`RunCheckHandler`, `NotificationDelivery`, `NotificationPlanner`, `IncidentsController`) são sequenciais entre histórias.

## Parallel Examples

- **Setup**: T001, T002, T003 e T005 juntas.
- **Foundational**: T006, T007, T008, T010, T011 e T014 juntas (T009, T012 e T013 sequenciais).
- **US1 (testes)**: T015–T020 juntas.
- **US3**: T038, T039, T040 juntas; T044 em paralelo com T042–T043.
- **US5**: T052, T053, T054 juntas.

## Implementation Strategy

- **MVP**: Setup + Foundational + **US1** (aviso de abertura ponta a ponta). Já entrega o valor central (ser avisado quando algo cai), com a infraestrutura de fila definitiva.
- **Incremental**: US2 fecha o ciclo do aviso; US3 reduz ruído; US4 torna o canal confiável (pode ser antecipada se o canal for instável); US5 dá visibilidade de suporte; Polish valida contrato, privacidade, carga e quickstart.
- **Atenção**: a validação de entrega real por WhatsApp (T066 da spec 002) deve ser concluída antes de liberar a feature; o desenvolvimento usa o remetente falso.
