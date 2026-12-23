---
description: "Task list for Incidentes de Indisponibilidade implementation"
---

# Tasks: Incidentes de Indisponibilidade

**Input**: Design documents from `/specs/004-incidents/`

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
- **Documentação**: `specs/004-incidents/`

**Ordem das fases**: segue a prioridade e a dependência técnica: US1 (P1) → US2 (P1) → US5 (P1) → US3 (P2) → US4 (P2). A US5 vem antes da US3 e da US4 porque grava as pausas que a disponibilidade (US4) consome e fecha os incidentes na reativação e na exclusão.

---

## Phase 1: Setup

**Purpose**: Utilitários de teste e tipos do frontend compartilhados por todas as histórias. Nenhuma dependência nova.

- [X] T001 [P] Add incident helpers to `tests/UptimeX.Api.IntegrationTests/Monitoring/MonitoringTestHost.cs` (path `Api/Monitoring/MonitoringTestHost.cs`): `CountIncidentsAsync(endpointId, status?)`, `GetIncidentsAsync(endpointId)` and a SQL seed helper that inserts incident and pause rows directly for a tenant/endpoint
- [X] T002 [P] Add the types of `contracts/openapi.yaml` (`IncidentStatus`, `Incident`, `IncidentPage`, `Availability`, list params) as TypeScript types in `frontend/src/features/incidents/api/incidentsApi.ts` (types only; functions arrive in the stories)

---

## Phase 2: Foundational (bloqueia todas as histórias)

**Purpose**: Formato dos dados, repositórios e migração.

**⚠️ CRITICAL**: Nenhuma história começa antes desta fase.

- [X] T003 [P] Create enum `IncidentStatus` in `src/UptimeX.Domain/Enums/IncidentStatus.cs` with the values of `Incident.Status` in `data-model.md`
- [X] T004 [P] Create entity shape `Incident` in `src/UptimeX.Domain/Entities/Incident.cs`: sealed class, private constructor and private setters for every field of `data-model.md` (`Incident.Id`, `Incident.TenantId`, `Incident.EndpointId`, `Incident.Status`, `Incident.StartedAtUtc`, `Incident.EndedAtUtc`, `Incident.FailureMessage`, `Incident.Description`, `Incident.ResolvedByUserId`, `Incident.CreatedAtUtc`) and public constants `MaxDescriptionLength` (per `Incident.Description`) and `MaxFailureMessageLength` (per `Incident.FailureMessage`); no behavior yet
- [X] T005 [P] Create entity shape `EndpointPause` in `src/UptimeX.Domain/Entities/EndpointPause.cs` with the fields of `EndpointPause` in `data-model.md` (`EndpointPause.Id`, `EndpointPause.TenantId`, `EndpointPause.EndpointId`, `EndpointPause.StartedAtUtc`, `EndpointPause.EndedAtUtc`); no behavior yet
- [X] T006 Add property `FailureStreakStartedAtUtc` (private setter) to `src/UptimeX.Domain/Entities/EndpointHealth.cs` per `EndpointHealth.FailureStreakStartedAtUtc` in `data-model.md`; behavior comes in US1
- [X] T007 Create `IIncidentRepository` and `IEndpointPauseRepository` in `src/UptimeX.Domain/Repositories/`: `IIncidentRepository` with `Add`, `GetByIdAsync(tenantId, id)`, `GetOpenByEndpointAsync(tenantId, endpointId)`, `GetViewAsync(tenantId, id)`, `ListAsync(tenantId, IncidentListFilter, page, pageSize)` returning `IncidentPage` of `IncidentView` (incident + endpoint name + endpoint active flag + resolver name), and `GetAvailabilityAsync(tenantId, endpointId?, from, to, now)` returning `EndpointAvailabilityRow` items; `IEndpointPauseRepository` with `Add` and `GetOpenAsync(tenantId, endpointId)`; declare the records (`IncidentListFilter`, `IncidentView`, `IncidentPage`, `EndpointAvailabilityRow`) in the same files
- [X] T008 [P] Create `IncidentConfiguration` in `src/UptimeX.Infrastructure/Persistence/Configurations/IncidentConfiguration.cs`: table `incidents`, snake_case columns, enum as text, `Status` as concurrency token (same technique as `RefreshTokenConfiguration`), check constraint `CK_incidents_closed_has_end` and the four indexes (including unique partial `UX_incidents_open_endpoint`) from `data-model.md`; lengths per `Incident.Description` and `Incident.FailureMessage`
- [X] T009 [P] Create `EndpointPauseConfiguration` in `src/UptimeX.Infrastructure/Persistence/Configurations/EndpointPauseConfiguration.cs`: table `endpoint_pauses`, unique partial index `UX_endpoint_pauses_open` and the tenant/endpoint index from `data-model.md`
- [X] T010 Map `EndpointHealth.FailureStreakStartedAtUtc` as column `failure_streak_started_at_utc` in `src/UptimeX.Infrastructure/Persistence/Configurations/EndpointHealthConfiguration.cs` and add `DbSet<Incident>` and `DbSet<EndpointPause>` to `src/UptimeX.Infrastructure/Persistence/AppDbContext.cs`
- [X] T011 Implement `IncidentRepository` (`Add`, `GetByIdAsync`, `GetOpenByEndpointAsync`; list/view/availability throw `NotImplementedException` until US2/US4) and `EndpointPauseRepository` in `src/UptimeX.Infrastructure/Persistence/Repositories/`, and register both in `src/UptimeX.Infrastructure/DependencyInjection.cs`
- [X] T012 Generate migration `AddIncidents` with `dotnet ef migrations add AddIncidents` in `src/UptimeX.Infrastructure/Persistence/Migrations/`; add the backfill SQL from R8 in `research.md` (pauses for inactive endpoints, `failure_streak_started_at_utc`, one open incident per non-deleted endpoint whose stored state is Offline) and review the generated script (no foreign keys)
- [X] T013 [P] Add `InMemoryIncidentRepository` and `InMemoryEndpointPauseRepository` to `tests/UptimeX.Application.Tests/Fakes/Fakes.cs` (path `Application/Fakes/Fakes.cs`) with tenant filtering, the open-incident uniqueness rule and a switch to throw `ConcurrencyConflictException` on the next save
- [X] T014 [P] Create migration backfill test `Api/Incidents/IncidentMigrationBackfillTests.cs`: migrate an isolated database to `AddMonitoring`, insert endpoints (Offline active, Offline inactive, inactive, deleted) with health rows, migrate to latest and assert the backfilled incidents, pauses and streak column

**Checkpoint**: banco e repositórios básicos prontos; a solução compila.

---

## Phase 3: User Story 1 - Registrar automaticamente a indisponibilidade como incidente (Priority: P1) 🎯 MVP

**Goal**: Offline abre exatamente um incidente (início na primeira falha); Online o encerra com duração.

**Independent Test**: levar um endpoint a Offline e ver um incidente aberto; voltá-lo a Online e ver o mesmo encerrado com início, fim e duração coerentes (`quickstart.md` cenários 1–4 e 12).

### Tests for User Story 1 ⚠️ escrever primeiro e ver falhar

- [X] T015 [P] [US1] Create `Domain/Entities/IncidentDomainTests.cs`: `Incident.Open` sets Open/start/message/no end; `ResolveAutomatically` sets end and status; closing an already closed incident fails with `incident_already_closed` without changing state; `EndpointHealth` records `FailureStreakStartedAtUtc` on the 0→1 failure, keeps it on later failures, clears it on success and on `Reset`
- [X] T016 [P] [US1] Create `Application/Incidents/IncidentLifecycleHandlerTests.cs` for `RunCheckHandler`: opens one incident on the failure that reaches the threshold with `StartedAtUtc` equal to the first failure; no incident below the threshold; Waiting→Offline opens; further failures keep the same incident; success closes as `ResolvedAutomatically` with the end at the check time; a new Offline after recovery opens another; a `ConcurrencyConflictException` or unique violation on save discards the check without throwing
- [X] T017 [P] [US1] Create `Api/Incidents/IncidentLifecycleTests.cs` (uses `MonitoringTestHost`): open after 3 failing cycles with `StartedAt` = first failure, no duplicates over more cycles, recovery closes with correct duration (±1 s), new cycle opens another, host restart keeps exactly one open incident, and two API instances over the same database produce exactly one incident per endpoint (20 endpoints)
- [X] T018 [P] [US1] Create `Api/Incidents/IncidentLogHygieneTests.cs`: capture logs during open/close and assert `IncidentOpened`/`IncidentClosed` contain ids and status only (no URL, failure message, description or token)

### Implementation for User Story 1

- [X] T019 [US1] Implement `Incident.Open(tenantId, endpointId, startedAt, failureMessage, now)`, `Incident.ResolveAutomatically(now)` and the shared `AlreadyClosed` error (`Conflict`, code `incident_already_closed`) in `src/UptimeX.Domain/Entities/Incident.cs`, honoring `Incident.EndedAtUtc` and `Incident.Status` rules in `data-model.md`
- [X] T020 [US1] Update `EndpointHealth.RecordResult` and `Reset` in `src/UptimeX.Domain/Entities/EndpointHealth.cs` to maintain `EndpointHealth.FailureStreakStartedAtUtc` as specified in `data-model.md`
- [X] T021 [US1] Update `RunCheckHandler` in `src/UptimeX.Application/Monitoring/Commands/RunCheck/RunCheckHandler.cs`: inject `IIncidentRepository`; after `RecordResult`, open (previous ≠ Offline and new = Offline, start = streak start ?? check start) or close (previous = Offline and new = Online) the incident in the same `SaveChangesAsync`; log `IncidentOpened`/`IncidentClosed`; catch `ConcurrencyConflictException` and `UniqueConstraintViolationException`, log `CheckDiscardedConflict` and return (R3); update the constructor arguments in the existing tests under `tests/` that build `RunCheckHandler`
- [X] T022 [US1] Implement the remaining repository behavior used here in `src/UptimeX.Infrastructure/Persistence/Repositories/IncidentRepository.cs` (`GetOpenByEndpointAsync` filtered by tenant and `status = Open`) and confirm `dotnet test` for Domain, Application and Api.IntegrationTests passes for the US1 tests

**Checkpoint**: US1 funcional e testável sozinha (MVP).

---

## Phase 4: User Story 2 - Consultar incidentes de um endpoint e da organização (Priority: P1)

**Goal**: Listas filtráveis e paginadas (organização e endpoint), detalhe, duração em andamento e destaque nos detalhes do endpoint.

**Independent Test**: com incidentes abertos e encerrados de vários endpoints, consultar as listas com filtros e conferir ordenação, paginação e conteúdo (`quickstart.md` cenários 5 e 11, interface 1–2).

### Tests for User Story 2 ⚠️

- [X] T023 [P] [US2] Create `Application/Incidents/ListIncidentsHandlerTests.cs`: validation by field (page < 1, pageSize outside 1–100, `from` after `to`, period over 366 days, unknown `status`), endpoint not found → `NotFound`, mapping of `isOngoing`/`durationSeconds`/`monitoringPaused`/`resolvedBy`, `GetIncidentHandler` not found
- [X] T024 [P] [US2] Create `Api/Incidents/IncidentQueryTests.cs`: organization list ordered by start descending, filters `status`, `endpointId`, `from`/`to` (overlap), pagination, `GET /endpoints/{id}/incidents`, `GET /incidents/{id}`, 404 for unknown id and unknown/deleted endpoint, 400 with per-field errors, cross-tenant access returns 404 (detail) and empty lists, incidents of a deleted endpoint still listed for the organization
- [X] T025 [P] [US2] Create frontend tests `frontend/src/features/incidents/components/IncidentList.test.tsx`, `IncidentStatusBadge.test.tsx` and `frontend/src/features/incidents/pages/IncidentListPage.test.tsx`: rows, status labels, ongoing duration, filters sent as query params, pagination, empty/loading/error states; add a test to `EndpointDetailsPage.test.tsx` for the ongoing-incident highlight and incident history

### Implementation for User Story 2

- [X] T026 [P] [US2] Create `IncidentDto` and `IncidentPageDto` (with `FromView`) in `src/UptimeX.Application/Incidents/Dtos/IncidentDtos.cs` per the DTO table in `data-model.md`
- [X] T027 [US2] Implement `ListIncidentsQuery`, `ListIncidentsQueryValidator` and `ListIncidentsHandler` in `src/UptimeX.Application/Incidents/Queries/ListIncidents/ListIncidentsHandler.cs` (organization when `EndpointId` is null; with an endpoint id, load the endpoint by tenant first and return `NotFound` otherwise); constants for page limits and the 366-day period; register in `src/UptimeX.Application/DependencyInjection.cs`
- [X] T028 [P] [US2] Implement `GetIncidentHandler` in `src/UptimeX.Application/Incidents/Queries/GetIncident/GetIncidentHandler.cs` and register it
- [X] T029 [US2] Implement `IncidentRepository.GetViewAsync` and `ListAsync` in `src/UptimeX.Infrastructure/Persistence/Repositories/IncidentRepository.cs`: tenant filter first, `JOIN endpoints` (no exclusion filter) and `LEFT JOIN users`, filters from "Consultas de leitura" in `data-model.md`, order `StartedAtUtc DESC, Id DESC`, total count query
- [X] T030 [US2] Create `IncidentsController` (`GET /api/v1/incidents`, `GET /api/v1/incidents/{id:guid}`) in `src/UptimeX.Api/Controllers/IncidentsController.cs` and add `GET /api/v1/endpoints/{id}/incidents` to `src/UptimeX.Api/Controllers/EndpointsController.cs`, translating `Result` to ProblemDetails; keep the existing path-count assertion in `Api/Contracts/OpenApiContractTests.cs` green by excluding the new incident paths from the 001 path count
- [X] T031 [P] [US2] Add `listIncidents`, `listEndpointIncidents`, `getIncident` and query keys to `frontend/src/features/incidents/api/incidentsApi.ts`; create `frontend/src/features/incidents/hooks/useIncidents.ts` with `useIncidents` and `useEndpointIncidents` (TanStack Query, `refetchInterval` 15 s)
- [X] T032 [P] [US2] Create `IncidentStatusBadge` in `frontend/src/features/incidents/components/IncidentStatusBadge.tsx` (+ `.module.css`) with PT-BR labels for the five statuses
- [X] T033 [US2] Create `IncidentList` in `frontend/src/features/incidents/components/IncidentList.tsx` (+ `.module.css`): endpoint name (link to details), badge, start, end, duration (marked "em andamento" when ongoing), reason, description as plain text; empty, loading and error states
- [X] T034 [US2] Create `IncidentListPage` in `frontend/src/features/incidents/pages/IncidentListPage.tsx` with filters (situação, endpoint, período), pagination and refresh; add route `/incidents` in `frontend/src/app/router.tsx` and an "Incidentes" link in the existing navigation
- [X] T035 [US2] Create `EndpointIncidents` in `frontend/src/features/incidents/components/EndpointIncidents.tsx` (ongoing-incident highlight from `status=open&pageSize=1` plus the endpoint's history via `IncidentList`) and render it in `frontend/src/features/endpoints/pages/EndpointDetailsPage.tsx`; add default MSW handlers for the incident routes in `frontend/src/test/handlers.ts`

**Checkpoint**: US1 e US2 funcionam de forma independente.

---

## Phase 5: User Story 5 - Consistência e isolamento dos incidentes (Priority: P1)

**Goal**: Pausa mantém o incidente aberto; reativação e exclusão o encerram; pausas são registradas; isolamento entre organizações.

**Independent Test**: desativar/reativar/excluir endpoints com incidente aberto e conferir as situações; acessar incidentes de outra organização (`quickstart.md` cenários 8, 9, 11 e 12).

### Tests for User Story 5 ⚠️

- [X] T036 [P] [US5] Extend `Domain/Entities/IncidentDomainTests.cs` (or add `EndpointPauseDomainTests.cs`): `CloseByReactivation` and `CloseByDeletion` set end/status and fail on closed incidents; `EndpointPause.Start` and `End` (end not before start, ending an ended pause fails)
- [X] T037 [P] [US5] Create `Application/Incidents/EndpointLifecycleIncidentTests.cs`: deactivating adds a pause and leaves the incident open; reactivating ends the pause, closes the incident as `ClosedByReactivation` and resets health; deleting closes the open incident as `ClosedByDeletion`; creating an inactive endpoint adds a pause; no incident → no change; failures leave state untouched
- [X] T038 [P] [US5] Create `Api/Incidents/IncidentConsistencyTests.cs`: pause keeps the incident open with `monitoringPaused = true`; reactivation closes it and the endpoint is Waiting; deletion closes it, it stays in `GET /incidents`, `GET /endpoints/{id}/incidents` → 404; no incident is opened while paused; a second organization sees none of these incidents and gets the same 404 as for an unknown id
- [X] T039 [P] [US5] Add a frontend test for the "monitoramento pausado" indicator in `frontend/src/features/incidents/components/IncidentList.test.tsx`

### Implementation for User Story 5

- [X] T040 [US5] Implement `Incident.CloseByReactivation(now)`, `Incident.CloseByDeletion(now)` in `src/UptimeX.Domain/Entities/Incident.cs` and `EndpointPause.Start(...)`/`End(now)` in `src/UptimeX.Domain/Entities/EndpointPause.cs` per `EndpointPause.EndedAtUtc` in `data-model.md`
- [X] T041 [US5] Update `SetEndpointStatusHandler` in `src/UptimeX.Application/Endpoints/Commands/SetEndpointStatus/SetEndpointStatusHandler.cs`: inject `IIncidentRepository` and `IEndpointPauseRepository`; deactivate → add a pause; reactivate → end the open pause and close the open incident as `ClosedByReactivation` (log `IncidentClosed`); update existing tests that construct the handler
- [X] T042 [US5] Update `DeleteEndpointHandler` in `src/UptimeX.Application/Endpoints/Commands/DeleteEndpoint/DeleteEndpointHandler.cs` to close the open incident as `ClosedByDeletion` in the same unit of work (log `IncidentClosed`); update existing tests that construct the handler
- [X] T043 [US5] Update `CreateEndpointHandler` in `src/UptimeX.Application/Endpoints/Commands/CreateEndpoint/CreateEndpointHandler.cs` so an endpoint created inactive also adds an open pause starting at its creation time; update existing tests that construct the handler
- [X] T044 [US5] Implement `EndpointPauseRepository.GetOpenAsync` (tenant + `ended_at_utc IS NULL`) in `src/UptimeX.Infrastructure/Persistence/Repositories/EndpointPauseRepository.cs` if not complete, and show the paused indicator in `frontend/src/features/incidents/components/IncidentList.tsx` and `EndpointIncidents.tsx` when `monitoringPaused` is true

**Checkpoint**: US1, US2 e US5 completas (todas as histórias P1).

---

## Phase 6: User Story 3 - Resolver manualmente um incidente com descrição (Priority: P2)

**Goal**: Resolver incidente aberto com descrição obrigatória; editar descrição de qualquer incidente; corrida com a recuperação resulta em um único encerramento.

**Independent Test**: resolver um incidente aberto com descrição; repetir (409); descrição inválida (400); anotar um incidente encerrado automaticamente (`quickstart.md` cenários 6 e 7).

### Tests for User Story 3 ⚠️

- [X] T045 [P] [US3] Extend `Domain/Entities/IncidentDomainTests.cs`: `ResolveManually` requires a description within `Incident.Description` rules (trimmed, empty/whitespace/over-limit fail) and records `Incident.ResolvedByUserId`; fails on closed incidents; `UpdateDescription` works on open and closed incidents without changing start, end, status or resolver
- [X] T046 [P] [US3] Create `Application/Incidents/ResolveIncidentHandlerTests.cs`: success, `NotFound` for another tenant, validation by field, already closed → `Conflict incident_already_closed`, `ConcurrencyConflictException` on save → the same conflict, state unchanged on failure; `UpdateIncidentDescriptionHandler` equivalents
- [X] T047 [P] [US3] Create `Api/Incidents/ManualResolutionTests.cs`: resolve returns 200 with `resolvedBy`, repeat → 409, empty and 1001-character description → 400, endpoint still Offline gets no new incident until Online then Offline again, description edit on an auto-resolved incident leaves start/end/status intact, two simultaneous resolves → one 200 and one 409, resolve racing with recovery → exactly one closing, cross-tenant resolve/description → 404, logs never contain the description
- [X] T048 [P] [US3] Create frontend tests `frontend/src/features/incidents/components/ResolveIncidentModal.test.tsx` and `IncidentDescriptionForm.test.tsx`: required description, 1000-character limit message, success closes the modal and refreshes, 409 message, 404 message

### Implementation for User Story 3

- [X] T049 [US3] Implement `Incident.ResolveManually(description, userId, now)` and `Incident.UpdateDescription(description)` in `src/UptimeX.Domain/Entities/Incident.cs` applying `Incident.Description` and `Incident.ResolvedByUserId` rules from `data-model.md`
- [X] T050 [US3] Implement `ResolveIncidentCommand`/validator/handler in `src/UptimeX.Application/Incidents/Commands/ResolveIncident/` and `UpdateIncidentDescriptionCommand`/validator/handler in `src/UptimeX.Application/Incidents/Commands/UpdateIncidentDescription/` (tenant from `ICurrentUser`, `ConcurrencyConflictException` → `Conflict incident_already_closed` on resolve, log `IncidentClosed` and `IncidentDescriptionUpdated` with ids only, return the refreshed `IncidentDto`); register both in `src/UptimeX.Application/DependencyInjection.cs`
- [X] T051 [US3] Add request contracts `IncidentDescriptionRequest` in `src/UptimeX.Api/Contracts/Incidents/` and routes `POST /api/v1/incidents/{id:guid}/resolution` and `PUT /api/v1/incidents/{id:guid}/description` to `src/UptimeX.Api/Controllers/IncidentsController.cs` (409 → ProblemDetails with `code`)
- [X] T052 [P] [US3] Create Zod schema `incidentDescriptionSchema` (1–1000, trimmed, PT-BR messages) in `frontend/src/features/incidents/schemas/incidentSchema.ts` and add `resolveIncident`, `updateIncidentDescription` to `incidentsApi.ts` plus mutation hooks in `useIncidents.ts` that invalidate the incident queries
- [X] T053 [US3] Create `ResolveIncidentModal` (pattern of `DeleteEndpointModal`) and `IncidentDescriptionForm` (React Hook Form + Zod) in `frontend/src/features/incidents/components/`, and wire "Resolver incidente" for open incidents and "Adicionar/editar descrição" for any incident in `IncidentList.tsx` and `EndpointIncidents.tsx`

**Checkpoint**: US3 funcional; incidentes podem ser resolvidos e anotados.

---

## Phase 7: User Story 4 - Ver a disponibilidade de um período (Priority: P2)

**Goal**: Percentual de disponibilidade, contagem de incidentes e tempo indisponível por endpoint e para a organização (média simples), com pausas descontadas.

**Independent Test**: com incidentes de duração conhecida, conferir percentual e tempo indisponível; casos dentro, parcialmente dentro, em andamento, pausado e endpoint criado no meio do período (`quickstart.md` cenário 10).

### Tests for User Story 4 ⚠️

- [X] T054 [P] [US4] Create `Application/Incidents/AvailabilityHandlerTests.cs`: defaults (last 24 hours, `to` = now), `from` after `to` and period over 366 days → validation by field, endpoint `NotFound`, percentage rounding to 2 decimals and clamping to 0–100, `null` when `monitoredSeconds = 0`, organization = simple mean of endpoints with monitored time and sums of incidents/downtime
- [X] T055 [P] [US4] Create `Api/Incidents/AvailabilityTests.cs` with the reference scenarios of SC-006 (tolerance 0.01 pp): incident inside, partially inside, ongoing, paused time discounted from monitored and downtime, endpoint created mid-period, no incidents → 100, no monitored time → null, organization mean over endpoints, deleted endpoints excluded from the organization figure, cross-tenant 404/empty
- [X] T056 [P] [US4] Create `Api/Incidents/IncidentPerformanceTests.cs`: seed 100,000 incidents (and pauses) for one organization via SQL and assert the paginated list and the organization availability each answer in < 1 s (SC-005)
- [X] T057 [P] [US4] Create frontend tests `frontend/src/features/incidents/components/AvailabilityCard.test.tsx`: period selector sends `from`/`to`, percentage and downtime shown, "Sem dados" for null, loading and error states

### Implementation for User Story 4

- [X] T058 [P] [US4] Create `AvailabilityDto` in `src/UptimeX.Application/Incidents/Dtos/AvailabilityDto.cs` per the DTO table in `data-model.md`
- [X] T059 [US4] Implement `IncidentRepository.GetAvailabilityAsync` in `src/UptimeX.Infrastructure/Persistence/Repositories/IncidentRepository.cs` with the interval-intersection SQL of R5 (`tstzrange`, tenant filter, per-endpoint rows with monitored seconds, downtime seconds and incident count; monitoring window `[max(from, created), min(to, deleted_at ?? now)]` minus pauses; downtime minus pause intersections); parameterized, no string concatenation
- [X] T060 [US4] Implement `GetEndpointAvailabilityHandler` and `GetOrganizationAvailabilityHandler` with a shared query validator in `src/UptimeX.Application/Incidents/Queries/GetAvailability/` (defaults, 366-day limit, percentage = 100 × (1 − downtime/monitored), rounding, simple mean for the organization over non-deleted endpoints) and register them
- [X] T061 [US4] Add `GET /api/v1/incidents/availability` to `src/UptimeX.Api/Controllers/IncidentsController.cs` (route declared before `{id:guid}`) and `GET /api/v1/endpoints/{id}/availability` to `src/UptimeX.Api/Controllers/EndpointsController.cs`
- [X] T062 [US4] Add `getEndpointAvailability`, `getOrganizationAvailability` and `useAvailability` hooks in `frontend/src/features/incidents/api/incidentsApi.ts` and `useIncidents.ts`; create `AvailabilityCard` in `frontend/src/features/incidents/components/AvailabilityCard.tsx` (+ `.module.css`) with period selector (24 h, 7 d, 30 d) and render it in `EndpointDetailsPage.tsx` (endpoint) and `IncidentListPage.tsx` (organization)

**Checkpoint**: todas as histórias funcionam.

---

## Phase 8: Polish & Cross-Cutting

- [X] T063 [P] Create `Api/Contracts/IncidentsOpenApiContractTests.cs` comparing the routes, methods, parameters and response schemas of the running API with `specs/004-incidents/contracts/openapi.yaml`
- [X] T064 [P] Document the incident behavior (statuses, availability rules) briefly in `README.md` under the monitoring section
- [X] T065 Run `dotnet build UptimeX.sln` and `dotnet test` for `tests/UptimeX.Domain.Tests`, `tests/UptimeX.Application.Tests` and `tests/UptimeX.Api.IntegrationTests` (one project per command), then `cd frontend && npm test -- --run && npx tsc --noEmit && npm run build`; fix every failure
- [X] T066 Run the manual scenarios of `specs/004-incidents/quickstart.md` against `docker compose --profile full up -d --build` and append a "Resultados da validação" section to `quickstart.md`; stop only the stack started here with `docker compose --profile full down`

---

## Dependencies & Execution Order

- **Phase 1 (Setup)** não tem dependências; **Phase 2 (Foundational)** bloqueia todas as histórias.
- **US1** depende só da Foundational e é o MVP.
- **US2** depende da Foundational; usa incidentes criados pela US1 apenas nos testes de integração (pode ser semeado por SQL com o helper do T001).
- **US5** depende da US1 (a entidade `Incident` e o `RunCheckHandler`) e altera handlers de endpoints existentes.
- **US3** depende da US1 (entidade) e da US2 (`IncidentDto`, controller e lista no frontend).
- **US4** depende da Foundational e da US5 (pausas gravadas pelos handlers; os testes de disponibilidade podem semear pausas por SQL) e da US2 (controller e página).
- **Polish** depende de todas as histórias desejadas.
- Dentro de cada história: testes → entidade/comportamento → handlers → repositório → controller → frontend.
- Tarefas na mesma entidade/arquivo (`Incident.cs`, `IncidentRepository.cs`, `IncidentsController.cs`, `EndpointsController.cs`, `IncidentList.tsx`, `EndpointDetailsPage.tsx`) não são paralelas entre histórias.

## Parallel Opportunities

- **Setup**: T001 e T002.
- **Foundational**: T003, T004 e T005 juntas; depois T008 e T009; T013 e T014 em paralelo com a configuração.
- **US1**: os quatro arquivos de teste (T015–T018) em paralelo.
- **US2**: T023–T025 (testes) em paralelo; DTOs, `GetIncidentHandler`, badge e API do frontend em paralelo.
- **US5**: os quatro testes (T036–T039) em paralelo.
- **US3**: T045–T048 em paralelo; schema Zod em paralelo com os handlers.
- **US4**: T054–T057 em paralelo; DTO em paralelo com o SQL.
- Exemplo (US1): `Domain/Entities/IncidentDomainTests.cs`, `Application/Incidents/IncidentLifecycleHandlerTests.cs`, `Api/Incidents/IncidentLifecycleTests.cs` e `Api/Incidents/IncidentLogHygieneTests.cs` ao mesmo tempo.

## Implementation Strategy

1. **MVP**: Setup → Foundational → US1 → validar o ciclo abrir/fechar na pilha real.
2. **Incremento P1**: US2 (consulta) → US5 (consistência e isolamento); cada fase termina com seus testes verdes.
3. **Incremento P2**: US3 (resolução manual) → US4 (disponibilidade).
4. **Polish**: contrato OpenAPI, README, validação completa e quickstart.
5. Marcar cada tarefa `[X]` ao concluir e registrar desvios do plano no relatório final.
