---
description: "Task list for Monitoramento Periódico de Endpoints implementation"
---

# Tasks: Monitoramento Periódico de Endpoints

**Input**: Design documents from `/specs/003-periodic-monitoring/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/openapi.yaml, quickstart.md, `.specify/memory/constitution.md`

**Tests**: Obrigatórios pela constituição (Princípio V). Escrever os testes primeiro e confirmar que falham antes da implementação correspondente.

**Organization**: Tarefas agrupadas por user story. Campos e restrições canônicas vivem em `data-model.md`; as tarefas citam `data-model.md` e `Entity.field` em vez de duplicar regras. Na fase Foundational as entidades nascem apenas com o formato dos dados persistidos; o comportamento (regras e `Result`) entra na história que o consome, depois dos testes.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: `US1`..`US5`, conforme spec.md
- Todas as tarefas incluem caminhos de arquivo exatos

## Path Conventions

- **Backend**: `src/`, `tests/` (seis projetos, sem projetos novos)
- **Frontend**: `frontend/src/`
- **Infraestrutura**: `docker-compose.yml`
- **Documentação**: `specs/003-periodic-monitoring/`

---

## Phase 1: Setup

**Purpose**: Dependência, configuração e opções do monitoramento.

- [X] T001 Add NuGet package `Quartz.Extensions.Hosting` 4.10.0 in `src/UptimeX.Infrastructure/UptimeX.Infrastructure.csproj`
- [X] T002 [P] Create `MonitoringOptions` in `src/UptimeX.Application/Monitoring/MonitoringOptions.cs` with the fields, defaults and ranges listed under "Política de monitoramento" in `data-model.md`, plus `Enabled` (default true) and `UserAgent`; add validation that fails startup with a clear message for out-of-range values
- [X] T003 [P] Add section `Monitoring` to `src/UptimeX.Api/appsettings.json` and `src/UptimeX.Api/appsettings.Development.json` (Development: `AllowPrivateDestinations=true`)
- [X] T004 [P] Add `Monitoring__*` variables (`FailureThreshold`, `RetentionDays`, `MaxConcurrency`, `ManualChecksPerMinute`) to the `api` service in `docker-compose.yml`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Modelo de dados, persistência, interfaces e infraestrutura de execução usados por todas as histórias.

**⚠️ CRITICAL**: nenhuma user story começa antes desta fase.

- [X] T005 [P] Create enums `EndpointHealthState`, `CheckOrigin`, `CheckFailureCategory` in `src/UptimeX.Domain/Enums/` with the values in "Enums (Domain)" of `data-model.md`
- [X] T006 [P] Create entity shape `CheckResult` in `src/UptimeX.Domain/Entities/CheckResult.cs` with all fields from `data-model.md` (`CheckResult.*`), private setters, no behavior yet
- [X] T007 [P] Create entity shape `EndpointHealth` in `src/UptimeX.Domain/Entities/EndpointHealth.cs` with all fields from `data-model.md` (`EndpointHealth.*`), private setters, no behavior yet
- [X] T008 [P] Create repository interfaces `IEndpointHealthRepository` and `ICheckResultRepository` in `src/UptimeX.Domain/Repositories/` covering: lazy get/upsert of health, claim of due endpoints, manual claim, release, history query with summary, purge in batches (signatures per "Operações transacionais" and "Consultas de leitura" in `data-model.md`)
- [X] T009 [P] Create application abstractions `IEndpointProbe` (input: URL, method, timeout; output: status code, response time, failure category) and `ICheckQueue` in `src/UptimeX.Application/Abstractions/`
- [X] T010 [P] Create EF configurations `CheckResultConfiguration` (table `check_results`, enum-as-text, `CheckResult.FailureMessage` max length, indexes in `data-model.md`) and `EndpointHealthConfiguration` (table `endpoint_health`, PK `EndpointHealth.EndpointId`, `EndpointHealth.LastFailureMessage` max length, index by tenant) in `src/UptimeX.Infrastructure/Persistence/Configurations/`; register DbSets in `src/UptimeX.Infrastructure/Persistence/AppDbContext.cs`
- [X] T011 Generate EF migration `AddMonitoring` in `src/UptimeX.Infrastructure/Persistence/Migrations/` and review the SQL (no FKs, indexes as in `data-model.md`)
- [X] T012 [P] Implement `DestinationGuard.IsBlocked(IPAddress)` in `src/UptimeX.Infrastructure/Monitoring/DestinationGuard.cs` covering every range listed in R4 of `research.md` and normalizing IPv4-mapped IPv6
- [X] T013 Implement `EndpointHealthRepository` and `CheckResultRepository` in `src/UptimeX.Infrastructure/Persistence/Repositories/` (raw SQL `FOR UPDATE OF e SKIP LOCKED` claim per R2; manual claim `UPDATE … WHERE LeaseUntilUtc IS NULL OR <= now`; batched purge per R7); register in `src/UptimeX.Infrastructure/DependencyInjection.cs`
- [X] T014 [P] Implement `CheckWorkQueue` (bounded `Channel`) in `src/UptimeX.Infrastructure/Monitoring/CheckWorkQueue.cs` implementing `ICheckQueue`
- [X] T015 Register Quartz (`RAMJobStore`), `MonitoringOptions`, `ICheckQueue`, `IEndpointProbe` and hosted services in `src/UptimeX.Infrastructure/DependencyInjection.cs`; skip jobs and workers when `Monitoring:Enabled=false`; fail startup if `AllowPrivateDestinations=true` outside Development/Testing
- [X] T016 [P] Create test fakes `FakeEndpointProbe` and in-memory health/check repositories in `tests/UptimeX.Application.Tests/Fakes/`
- [X] T017 [P] Update the integration test fixture in `tests/UptimeX.Api.IntegrationTests/Infrastructure/` to set `Monitoring:Enabled=false`, `AllowPrivateDestinations=true`, expose the dispatcher/worker for direct invocation, and provide a controllable `TimeProvider` and a local Kestrel target server helper

**Checkpoint**: base pronta; histórias podem começar.

---

## Phase 3: User Story 1 - Verificar automaticamente e registrar o resultado (Priority: P1) 🎯 MVP

**Goal**: endpoints ativos são verificados no intervalo, cada verificação é registrada uma vez, sem sobreposição.

**Independent Test**: criar endpoint ativo apontando para o servidor de teste; acionar o despachante; ver uma verificação persistida com código, tempo e resultado; sem duplicata e sem verificação de inativos.

### Tests for User Story 1 ⚠️ (write first, must fail)

- [X] T018 [P] [US1] Domain tests for `Endpoint.Evaluate` (success only when status in `Endpoint.ExpectedStatusCodes`) in `tests/UptimeX.Domain.Tests/Entities/EndpointEvaluateTests.cs`
- [X] T019 [P] [US1] Domain tests for `CheckResult` factories and invariants (`CheckResult.IsSuccess`, `CheckResult.StatusCode`, `CheckResult.FailureCategory`) in `tests/UptimeX.Domain.Tests/Entities/CheckResultTests.cs`
- [X] T020 [P] [US1] Application tests for `RunCheckHandler` (success, unexpected code, timeout, connection failure, internal error captured as `InternalError`, one record per run) in `tests/UptimeX.Application.Tests/Monitoring/RunCheckHandlerTests.cs`
- [X] T021 [P] [US1] Application tests for `CheckDispatcher` (only active, non-deleted, due endpoints; capacity-limited batch; no overlap while leased) in `tests/UptimeX.Application.Tests/Monitoring/CheckDispatcherTests.cs`
- [X] T022 [P] [US1] Integration tests: due endpoint is checked once, inactive/deleted are skipped, response time and status stored, redirect not followed, body never stored, timeout enforced, in `tests/UptimeX.Api.IntegrationTests/Monitoring/PeriodicCheckTests.cs`

### Implementation for User Story 1

- [X] T023 [US1] Add `Endpoint.Evaluate(int statusCode)` in `src/UptimeX.Domain/Entities/Endpoint.cs`
- [X] T024 [US1] Add `CheckResult.Success(...)`/`CheckResult.Failure(...)` factories with the invariants of `data-model.md` (`CheckResult.*`) and fixed PT-BR messages per `CheckFailureCategory` in `src/UptimeX.Domain/Entities/CheckResult.cs`
- [X] T025 [US1] Implement `HttpEndpointProbe` in `src/UptimeX.Infrastructure/Monitoring/HttpEndpointProbe.cs`: `SocketsHttpHandler` with `UseProxy=false`, `AllowAutoRedirect=false`, no decompression/cookies, header-size cap, `ResponseHeadersRead`, per-request timeout, body discarded, exception→category mapping (R4, R5)
- [X] T026 [US1] Implement `RunCheckHandler` in `src/UptimeX.Application/Monitoring/Commands/RunCheck/RunCheckHandler.cs`: load endpoint, probe, build `CheckResult`, persist once, release lease (state update arrives in US2); catch unexpected errors as `InternalError`
- [X] T027 [US1] Implement `CheckDispatcher` in `src/UptimeX.Application/Monitoring/CheckDispatcher.cs`: claim due endpoints (limit by free worker capacity), enqueue `CheckWork`
- [X] T028 [P] [US1] Implement `CheckWorkerService` (`BackgroundService`, `MaxConcurrency` workers, per-item try/catch) in `src/UptimeX.Infrastructure/Monitoring/CheckWorkerService.cs`
- [X] T029 [P] [US1] Implement `DispatchChecksJob` (`[DisallowConcurrentExecution]`, trigger every `DispatchIntervalSeconds`) in `src/UptimeX.Infrastructure/Monitoring/Jobs/DispatchChecksJob.cs` and register it in `DependencyInjection.cs`
- [X] T030 [US1] Register handlers (`RunCheckHandler`, `CheckDispatcher`) in `src/UptimeX.Application/DependencyInjection.cs`
- [X] T031 [US1] Add structured logs `CheckCompleted` and `CheckInternalError` (no URL, headers, body, resolved IP) per R12 in `RunCheckHandler`

**Checkpoint**: US1 funciona e é testável sozinha.

---

## Phase 4: User Story 2 - Ver o estado atual de cada endpoint (Priority: P1)

**Goal**: Online/Offline/Aguardando/Pausado na lista e nos detalhes, com limite de falhas.

**Independent Test**: sequência de sucessos/falhas leva `Waiting → Online → Offline → Online`; desativar mostra `Paused`; reativar volta a `Waiting`.

### Tests for User Story 2 ⚠️

- [X] T032 [P] [US2] Domain tests for `EndpointHealth.RecordResult` (threshold, recovery on first success, `LastStateChangedAtUtc`) and `Reset` in `tests/UptimeX.Domain.Tests/Entities/EndpointHealthTests.cs`
- [X] T033 [P] [US2] Application tests: `RunCheckHandler` updates health; `SetEndpointStatusHandler` resets on reactivation; `ListEndpoints` state filter incl. `Paused`; threshold change applies on next check, in `tests/UptimeX.Application.Tests/Monitoring/EndpointHealthFlowTests.cs`
- [X] T034 [P] [US2] Integration tests: `health` in list and details, `state` filter, offline after N failures, recovery, pause/reactivate, tenant isolation of listing, in `tests/UptimeX.Api.IntegrationTests/Monitoring/EndpointStateTests.cs`
- [X] T035 [P] [US2] Frontend tests for `EndpointStatusBadge`, state filter and `EndpointHealthCard` in `frontend/src/features/endpoints/components/EndpointStatusBadge.test.tsx` and `frontend/src/features/endpoints/pages/EndpointListPage.test.tsx`

### Implementation for User Story 2

- [X] T036 [US2] Add `EndpointHealth.RecordResult(...)` and `EndpointHealth.Reset(...)` per "Transições" in `data-model.md` in `src/UptimeX.Domain/Entities/EndpointHealth.cs`
- [X] T037 [US2] Extend `RunCheckHandler` to lock the health row, apply `RecordResult` with `MonitoringOptions.FailureThreshold`, and save result + state in one transaction (R6); log `EndpointStateChanged`
- [X] T038 [US2] Add `EndpointHealthDto` and `Health` to `EndpointDto` in `src/UptimeX.Application/Endpoints/Dtos/` (derive `Paused` from `Endpoint.IsActive`); update `GetEndpointById` and `ListEndpoints` handlers to join health
- [X] T039 [US2] Add `state` filter to `ListEndpointsQuery` and its validator, and to `IEndpointRepository.ListAsync`/`EndpointRepository` in `src/UptimeX.Application/Endpoints/Queries/ListEndpoints/`, `src/UptimeX.Domain/Repositories/IEndpointRepository.cs`, `src/UptimeX.Infrastructure/Persistence/Repositories/EndpointRepository.cs`
- [X] T040 [US2] Call `EndpointHealth.Reset` in `SetEndpointStatusHandler` on reactivation (same unit of work) in `src/UptimeX.Application/Endpoints/Commands/SetEndpointStatus/`
- [X] T041 [US2] Expose `state` query param and updated schemas in `src/UptimeX.Api/Controllers/EndpointsController.cs`; update Swagger and contract test in `tests/UptimeX.Api.IntegrationTests/Contracts/`
- [X] T042 [P] [US2] Add types, `state` filter and health fields to `frontend/src/features/endpoints/api/endpointsApi.ts` and `frontend/src/test/handlers.ts`
- [X] T043 [P] [US2] Create `EndpointStatusBadge` (+ `.module.css`) and `EndpointHealthCard` (+ `.module.css`) in `frontend/src/features/endpoints/components/`
- [X] T044 [US2] Show badge and "última verificação" and add state filter in `frontend/src/features/endpoints/pages/EndpointListPage.tsx` and `frontend/src/features/endpoints/components/EndpointFilters.tsx`; show `EndpointHealthCard` in `EndpointDetailsPage.tsx`; poll with `refetchInterval` 15 s (paused in background tabs) in `frontend/src/features/endpoints/hooks/useEndpoints.ts`

**Checkpoint**: US1 + US2 entregam o MVP de monitoramento visível.

---

## Phase 5: User Story 5 - Segurança: SSRF e isolamento (Priority: P1)

**Goal**: nunca conectar a destinos internos; tudo isolado por organização.

**Independent Test**: endpoints para loopback, privados, metadados de nuvem, IPv6 e nome que resolve para loopback falham com "destino não permitido" sem conexão; acessos cruzados dão 404.

### Tests for User Story 5 ⚠️

- [X] T045 [P] [US5] Domain/Infrastructure unit tests for `DestinationGuard` (table of allowed/blocked IPs incl. `169.254.169.254`, `100.64/10`, `fc00::/7`, IPv4-mapped) in `tests/UptimeX.Domain.Tests/Monitoring/DestinationGuardTests.cs` (or the Infrastructure-referencing test project if Domain cannot reference it; document choice in the test file header)
- [X] T046 [P] [US5] Integration tests with protection ON: a real listener on loopback receives zero connections; IP literals (v4/v6), hostname resolving to loopback, and DNS with mixed public/private records all yield `BlockedDestination`; production-like startup fails when `AllowPrivateDestinations=true`, in `tests/UptimeX.Api.IntegrationTests/Monitoring/SsrfProtectionTests.cs`
- [X] T047 [P] [US5] Integration tests for cross-tenant access (state, history, manual check → 404 identical to nonexistent) in `tests/UptimeX.Api.IntegrationTests/Isolation/MonitoringIsolationTests.cs`
- [X] T048 [P] [US5] Log hygiene test (no URL with credentials/query, headers, body, resolved IP, secrets) in `tests/UptimeX.Api.IntegrationTests/Monitoring/MonitoringLogHygieneTests.cs`

### Implementation for User Story 5

- [X] T049 [US5] Add `ConnectCallback` to `HttpEndpointProbe`: resolve host, reject if any address is blocked via `DestinationGuard` (unless `AllowPrivateDestinations`), connect `Socket` directly to the validated IP, keep TLS SNI/validation on the original host (R4) in `src/UptimeX.Infrastructure/Monitoring/HttpEndpointProbe.cs`
- [X] T050 [US5] Map blocked destination to `CheckFailureCategory.BlockedDestination` with message "destino não permitido" and log `DestinationBlocked` (endpoint id only) in `HttpEndpointProbe` and `RunCheckHandler`
- [X] T051 [US5] Ensure every new repository method filters by `TenantId` and that worker/dispatcher use the endpoint's own `TenantId`, never external input, in `src/UptimeX.Infrastructure/Persistence/Repositories/`

**Checkpoint**: sistema seguro para operar com endpoints de usuários.

---

## Phase 6: User Story 3 - Histórico de verificações (Priority: P2)

**Goal**: histórico paginado e filtrável com resumo.

**Independent Test**: com verificações de sucesso e falha, filtros por período/resultado/código retornam a lista e o resumo coerentes; filtros inválidos dão 400.

### Tests for User Story 3 ⚠️

- [X] T052 [P] [US3] Application tests for `ListChecksHandler` and validator (from>to, window beyond retention, statusCode range, unknown result, pageSize) in `tests/UptimeX.Application.Tests/Monitoring/ListChecksHandlerTests.cs`
- [X] T053 [P] [US3] Integration tests: ordering, pagination, each filter, summary (total, rate, average response time over responses only), empty history, 100k-row performance target (< 1 s) in `tests/UptimeX.Api.IntegrationTests/Monitoring/CheckHistoryTests.cs`
- [X] T054 [P] [US3] Frontend tests for `CheckHistory` (filters, pagination, summary, empty/loading/error) in `frontend/src/features/endpoints/components/CheckHistory.test.tsx`

### Implementation for User Story 3

- [X] T055 [P] [US3] Create DTOs `CheckResultDto`, `CheckSummaryDto`, `CheckHistoryDto` in `src/UptimeX.Application/Monitoring/Dtos/` per `contracts/openapi.yaml`
- [X] T056 [US3] Implement `ListChecksQuery`, validator and `ListChecksHandler` in `src/UptimeX.Application/Monitoring/Queries/ListChecks/` (resolve endpoint by tenant first → `NotFound`)
- [X] T057 [US3] Implement `CheckResultRepository.ListAsync` with filters and single aggregate query in `src/UptimeX.Infrastructure/Persistence/Repositories/CheckResultRepository.cs`
- [X] T058 [US3] Add `GET /api/v1/endpoints/{id}/checks` (`ListChecksRequest` in `src/UptimeX.Api/Contracts/Endpoints/`) to `src/UptimeX.Api/Controllers/EndpointsController.cs`; register handler in `src/UptimeX.Application/DependencyInjection.cs`
- [X] T059 [P] [US3] Add `checks` API calls and `useEndpointChecks` hook in `frontend/src/features/endpoints/api/endpointsApi.ts` and `frontend/src/features/endpoints/hooks/useEndpointChecks.ts`; MSW handlers in `frontend/src/test/handlers.ts`
- [X] T060 [US3] Create `CheckHistory` (+ `.module.css`) with filters, pagination, summary, local-time display and UTC filter params, and mount it in `frontend/src/features/endpoints/pages/EndpointDetailsPage.tsx`

---

## Phase 7: Verificar agora (FR-026/FR-027, atende US1 cenário 7)

**Goal**: pedido manual assíncrono, sem duplicar execução, com limite por usuário.

**Independent Test**: `POST …/checks` → 202 e uma verificação `Manual` aparece; repetir durante execução → 409; pausado → 409; excedido o limite → 429; outro tenant → 404.

### Tests ⚠️

- [X] T061 [P] [US1] Application tests for `RunManualCheckHandler` (accepted, paused, in progress, not found/other tenant, does not change `EndpointHealth.LastScheduledStartedAtUtc`) in `tests/UptimeX.Application.Tests/Monitoring/RunManualCheckHandlerTests.cs`
- [X] T062 [P] [US1] Integration tests (202, 409 codes `check_in_progress`/`endpoint_paused`, 429 with `Retry-After`, manual origin in history, no extra runs on duplicates) in `tests/UptimeX.Api.IntegrationTests/Monitoring/ManualCheckTests.cs`
- [X] T063 [P] [US1] Frontend tests for `RunCheckButton` (accepted, busy, 409, 429 message with wait time) in `frontend/src/features/endpoints/components/RunCheckButton.test.tsx`

### Implementation

- [X] T064 [US1] Implement `RunManualCheckCommand`/`RunManualCheckHandler` in `src/UptimeX.Application/Monitoring/Commands/RunManualCheck/` using the manual claim and `ICheckQueue` with `CheckOrigin.Manual`; return `Conflict` with codes `check_in_progress` / `endpoint_paused`
- [X] T065 [US1] Add `POST /api/v1/endpoints/{id}/checks` returning 202 to `src/UptimeX.Api/Controllers/EndpointsController.cs`; add rate-limit policy `manual-check` (per user `sub`, `MonitoringOptions.ManualChecksPerMinute`) in `src/UptimeX.Api/Extensions/RateLimitingExtensions.cs`; map conflict codes in `ResultHttpExtensions.cs`
- [X] T066 [P] [US1] Create `RunCheckButton` (+ `.module.css`) in `frontend/src/features/endpoints/components/`; poll every 3 s for up to 30 s after a request; add to `EndpointDetailsPage.tsx`

---

## Phase 8: User Story 4 - Resiliência e coerência com mudanças (Priority: P2)

**Goal**: isolamento de falhas, reconciliação após reinício, execução única entre instâncias, mudanças de configuração aplicadas, retenção.

**Independent Test**: parar/reiniciar a API gera no máximo uma verificação por endpoint; duas instâncias não duplicam; editar intervalo/URL vale na hora; histórico expirado é removido.

### Tests for User Story 4 ⚠️

- [X] T067 [P] [US4] Integration tests: one failing/slow endpoint does not delay others; simulated downtime yields at most one catch-up check per endpoint; expired lease re-queues, in `tests/UptimeX.Api.IntegrationTests/Monitoring/ResilienceTests.cs`
- [X] T068 [P] [US4] Integration tests: two factories on the same database never duplicate a check per interval, in `tests/UptimeX.Api.IntegrationTests/Monitoring/MultiInstanceTests.cs`
- [X] T069 [P] [US4] Integration tests: interval/URL/method/expected-codes edits apply on next pass; deleted endpoint stops and history is preserved (not exposed), in `tests/UptimeX.Api.IntegrationTests/Monitoring/ConfigurationChangeTests.cs`
- [X] T070 [P] [US4] Application and integration tests for `RetentionPurger` (only older than `MonitoringOptions.RetentionDays`, batches, health untouched) in `tests/UptimeX.Application.Tests/Monitoring/RetentionPurgerTests.cs` and `tests/UptimeX.Api.IntegrationTests/Monitoring/RetentionTests.cs`

### Implementation for User Story 4

- [X] T071 [US4] Implement `RetentionPurger` in `src/UptimeX.Application/Monitoring/Commands/PurgeOldChecks/` and `PurgeChecksJob` (daily cron + once after boot) in `src/UptimeX.Infrastructure/Monitoring/Jobs/PurgeChecksJob.cs`; log `ChecksPurged`
- [X] T072 [US4] Harden the claim SQL: lease expiry recovery, ordering by lateness, and no catch-up burst (compare only with `EndpointHealth.LastScheduledStartedAtUtc`) in `src/UptimeX.Infrastructure/Persistence/Repositories/EndpointHealthRepository.cs`
- [X] T073 [US4] Ensure deleted/deactivated endpoints are excluded from claims and results are discarded safely if the endpoint changed mid-run, in `RunCheckHandler` and `EndpointHealthRepository`

---

## Phase 9: Polish & Cross-Cutting Concerns

- [X] T074 [P] Update Swagger examples and verify `contracts/openapi.yaml` matches the generated document in `tests/UptimeX.Api.IntegrationTests/Contracts/`
- [X] T075 [P] Document `Monitoring__*` configuration in `README.md` (if present) and `docker-compose.yml` comments
- [X] T076 Run `dotnet build UptimeX.sln` (0 warnings), `dotnet test UptimeX.sln`, and in `frontend/`: `npm test -- --run`, `npx tsc --noEmit`, `npm run build`
- [X] T077 Run the manual scenarios of `specs/003-periodic-monitoring/quickstart.md` against `docker compose --profile full up -d --build` and append a "Resultados da validação" section with dates and outcomes
- [X] T078 Verify performance goals (1.000 endpoints with ±10 s precision; claim query < 50 ms) with a seeded load test and record results in `quickstart.md`

---

## Dependencies & Execution Order

- Phase 1 → Phase 2 (blocks all) → stories.
- US1 (Phase 3) first; US2 (Phase 4) builds on US1's `RunCheckHandler`; US5 (Phase 5) hardens the probe from US1 and **must ship together with US1/US2 before any real use**; US3 (Phase 6) depends only on Phase 2 + US1 data; "Verificar agora" (Phase 7) depends on US1 and US2 (paused/health); US4 (Phase 8) depends on US1/US2.
- Within a story: tests → domain → application → infrastructure → API → frontend.

## Parallel Opportunities

- Phase 2: T005–T010, T012, T014, T016, T017 in parallel (different files).
- US1 tests T018–T022 together; T028 and T029 together.
- US2 frontend (T042, T043) parallel to backend T036–T041.
- US3 frontend (T059) parallel to backend T055–T058.
- After US1+US2: US3, US5 and Phase 7 can proceed in parallel by different developers.

## Implementation Strategy

1. **MVP**: Phases 1–2, US1, US2 and US5 (monitoring running, visible and safe).
2. Add US3 (history) and "Verificar agora".
3. Add US4 hardening and retention, then Polish.
4. Validate each checkpoint with the story's independent test before moving on.
