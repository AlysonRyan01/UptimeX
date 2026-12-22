---
description: "Task list for Cadastro e Gerenciamento de APIs implementation"
---

# Tasks: Cadastro e Gerenciamento de APIs

**Input**: Design documents from `/specs/001-api-endpoint-management/`

**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/openapi.yaml, quickstart.md, `.specify/memory/constitution.md`

**Tests**: Obrigatórios pela constituição (Princípio V) e incluídos em todas as user stories.
Escrever os testes primeiro e confirmar que falham antes da implementação correspondente.

**Organization**: Tarefas agrupadas por user story para permitir implementação, teste e entrega
independentes. Os campos e restrições canônicas vivem em `data-model.md`; as tarefas de
implementação citam `data-model.md` e `Entity.field` em vez de duplicar regras.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: User story correspondente (`US1`, `US2`, `US3`)
- Todas as tarefas incluem caminhos de arquivo exatos

## Path Conventions

- **Backend (web API em camadas)**: `src/`, `tests/`
- **Frontend (SPA)**: `frontend/src/`
- **Infraestrutura**: `src/UptimeX.Api/Dockerfile`, `frontend/Dockerfile`, `docker-compose.yml`, `.github/workflows/ci.yml`
- **Documentação da feature**: `specs/001-api-endpoint-management/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Inicialização da solução backend em camadas, SPA frontend, containers e CI.

- [X] T001 Create backend solution and the six required projects with references per plan: `UptimeX.sln`, `src/UptimeX.Domain/UptimeX.Domain.csproj`, `src/UptimeX.Shared/UptimeX.Shared.csproj`, `src/UptimeX.Application/UptimeX.Application.csproj`, `src/UptimeX.Infrastructure/UptimeX.Infrastructure.csproj`, `src/UptimeX.Api/UptimeX.Api.csproj`, `tests/UptimeX.Domain.Tests/UptimeX.Domain.Tests.csproj`, `tests/UptimeX.Application.Tests/UptimeX.Application.Tests.csproj`, `tests/UptimeX.Api.IntegrationTests/UptimeX.Api.IntegrationTests.csproj` (Shared -> none; Domain -> Shared; Application -> Domain/Shared; Infrastructure -> Application/Domain; API -> Application/Infrastructure; tests -> corresponding projects)
- [X] T002 [P] Configure shared backend build settings in `Directory.Build.props` (.NET 10, C# 14, nullable enabled, implicit usings, deterministic build, warnings as errors)
- [X] T003 [P] Add NuGet dependencies to backend project files: ASP.NET Core controllers/OpenAPI/Swashbuckle, JWT Bearer, EF Core 10 + Npgsql, FluentValidation, Serilog, xUnit, Testcontainers.PostgreSql, Microsoft.AspNetCore.Mvc.Testing in `src/UptimeX.Application/UptimeX.Application.csproj`, `src/UptimeX.Infrastructure/UptimeX.Infrastructure.csproj`, `src/UptimeX.Api/UptimeX.Api.csproj`, `tests/UptimeX.Domain.Tests/UptimeX.Domain.Tests.csproj`, `tests/UptimeX.Application.Tests/UptimeX.Application.Tests.csproj`, `tests/UptimeX.Api.IntegrationTests/UptimeX.Api.IntegrationTests.csproj`
- [X] T004 [P] Initialize the React + TypeScript SPA with Vite, React Router, TanStack Query, React Hook Form, Zod, Vitest, React Testing Library and MSW in `frontend/package.json`, `frontend/package-lock.json`, `frontend/vite.config.ts`, `frontend/tsconfig.json`, `frontend/index.html`, and configure Vite proxy `/api` -> `http://localhost:5080`
- [X] T005 [P] Add Docker local environment: PostgreSQL service in `docker-compose.yml`, API image in `src/UptimeX.Api/Dockerfile`, and SPA image in `frontend/Dockerfile`
- [X] T006 [P] Add GitHub Actions CI workflow with backend build/test and frontend install/test/build jobs in `.github/workflows/ci.yml`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Result pattern, domínio, persistência, autenticação, tratamento de erros, test harness e shell do frontend que todas as histórias consomem.

**⚠️ CRITICAL**: Nenhuma user story pode começar antes desta fase estar completa.

- [X] T007 Implement the custom Result pattern types `ErrorType` (`Validation`, `NotFound`, `Conflict`), `Error` (code, message, type, field errors map, static factories), `Result` and `Result<T>` (success/failure, value only on success) per constitution Principle VI and `research.md` in `src/UptimeX.Domain/Common/ErrorType.cs`, `src/UptimeX.Domain/Common/Error.cs`, `src/UptimeX.Domain/Common/Result.cs`
- [X] T008 [P] Add Result pattern unit tests covering success/failure, error types, validation errors map and non-throwing failure behavior in `tests/UptimeX.Domain.Tests/Common/ResultTests.cs`
- [X] T009 [P] Create shared `PagedResult<T>` in the leaf Shared project (per `data-model.md` Derived/Query Views, used by Domain repository interfaces) and application boundaries/helpers: `ICurrentUser` (`TenantId`, `UserId`), simple `IUnitOfWork` (`SaveChangesAsync` only), and FluentValidation `ValidationResult` -> `Error.Validation` conversion in `src/UptimeX.Shared/PagedResult.cs`, `src/UptimeX.Application/Abstractions/ICurrentUser.cs`, `src/UptimeX.Application/Abstractions/IUnitOfWork.cs`, `src/UptimeX.Application/Common/ValidationResultExtensions.cs`
- [X] T010 [P] Implement `Endpoint` entity and `EndpointHttpMethod` enum with Result-returning factory/mutations (`Create`, `Update`, `SetActive`, `SoftDelete`) and domain invariants, no state mutation on failure, for all constrained fields in `data-model.md`: `Endpoint.Id`, `Endpoint.TenantId`, `Endpoint.GroupId`, `Endpoint.Name`, `Endpoint.Url`, `Endpoint.HttpMethod`, `Endpoint.IntervalSeconds`, `Endpoint.TimeoutSeconds`, `Endpoint.ExpectedStatusCodes`, `Endpoint.IsActive`, `Endpoint.IsDeleted`, `Endpoint.DeletedAtUtc`, `Endpoint.CreatedAtUtc`, `Endpoint.UpdatedAtUtc` in `src/UptimeX.Domain/Entities/Endpoint.cs`, `src/UptimeX.Domain/Enums/EndpointHttpMethod.cs`
- [X] T011 [P] Implement `EndpointGroup` entity with Result-returning `Create`/`Update`, trimmed name, uppercase invariant `NormalizedName`, optional normalized description, for all constrained fields in `data-model.md`: `EndpointGroup.Id`, `EndpointGroup.TenantId`, `EndpointGroup.Name`, `EndpointGroup.NormalizedName`, `EndpointGroup.Description`, `EndpointGroup.CreatedAtUtc`, `EndpointGroup.UpdatedAtUtc` in `src/UptimeX.Domain/Entities/EndpointGroup.cs`
- [X] T012 [P] Configure EF Core mapping for Endpoint table, composite FK `(GroupId, TenantId)` with `ON DELETE RESTRICT`, check constraints, indexes and soft-delete filter source per `data-model.md` (`Endpoint.GroupId`, `Endpoint.Name`, `Endpoint.Url`, `Endpoint.HttpMethod`, `Endpoint.IntervalSeconds`, `Endpoint.TimeoutSeconds`, `Endpoint.ExpectedStatusCodes`, `Endpoint.IsDeleted`, `Endpoint.DeletedAtUtc`, `Endpoint.TenantId`) in `src/UptimeX.Infrastructure/Persistence/Configurations/EndpointConfiguration.cs`
- [X] T013 [P] Configure EF Core mapping for EndpointGroup table, alternate key `(Id, TenantId)`, unique index `(TenantId, NormalizedName)`, checks and index per `data-model.md` (`EndpointGroup.Id`, `EndpointGroup.TenantId`, `EndpointGroup.Name`, `EndpointGroup.NormalizedName`, `EndpointGroup.Description`) in `src/UptimeX.Infrastructure/Persistence/Configurations/EndpointGroupConfiguration.cs`
- [X] T014 [P] Implement `AppDbContext` with `DbSet<Endpoint>`/`DbSet<EndpointGroup>`, apply configurations, global soft-delete query filter for Endpoint, and simple `UnitOfWork` implementing `IUnitOfWork.SaveChangesAsync` in `src/UptimeX.Infrastructure/Persistence/AppDbContext.cs`, `src/UptimeX.Infrastructure/Persistence/UnitOfWork.cs`
- [X] T015 [P] Define tenant-scoped repository interfaces returning the shared `PagedResult<T>` for paged lists: `IEndpointRepository` (get by id, paged list with search/groupId/ungrouped/isActive, add, get by group, count by group ids) and `IEndpointGroupRepository` (get by id, paged list, name-exists normalized, add, remove) with mandatory `tenantId` on every method in `src/UptimeX.Domain/Repositories/IEndpointRepository.cs`, `src/UptimeX.Domain/Repositories/IEndpointGroupRepository.cs`
- [X] T016 [P] Implement EF Core `EndpointRepository` with explicit `TenantId` and `IsDeleted` filters, stable name ordering, wildcard-escaped case-insensitive search, group counts and tracked mutations in `src/UptimeX.Infrastructure/Persistence/Repositories/EndpointRepository.cs`
- [X] T017 [P] Implement EF Core `EndpointGroupRepository` with explicit `TenantId` filters, normalized-name uniqueness lookup, paged name ordering and tracked mutations in `src/UptimeX.Infrastructure/Persistence/Repositories/EndpointGroupRepository.cs`
- [X] T018 [P] Register Application/Infrastructure services and DI extension methods (`AddApplication`, `AddInfrastructure` with DbContext, repositories and `IUnitOfWork`) in `src/UptimeX.Application/DependencyInjection.cs`, `src/UptimeX.Infrastructure/DependencyInjection.cs`
- [X] T019 [P] Implement authentication seams: `CurrentUser` reading `tenant_id`/`org_id` fallback `sub`, JWT Bearer production configuration, and Development-only header handler (`X-Dev-Tenant-Id`, `X-Dev-User-Id`) that fails startup if enabled outside Development per `research.md` in `src/UptimeX.Api/Security/CurrentUser.cs`, `src/UptimeX.Api/Security/JwtAuthenticationExtensions.cs`, `src/UptimeX.Api/Security/DevelopmentAuthenticationHandler.cs`
- [X] T020 [P] Implement Result -> HTTP mapping (`Validation` -> 400 ProblemDetails with `errors`; `NotFound` -> generic 404; `Conflict` -> 409 with `code`) and middleware for unexpected exceptions only (Serilog log + generic 500 with `traceId`) in `src/UptimeX.Api/Extensions/ResultHttpExtensions.cs`, `src/UptimeX.Api/Middleware/ExceptionHandlingMiddleware.cs`
- [X] T021 Wire API baseline with Serilog, controllers, Swagger/OpenAPI, ProblemDetails, authentication/authorization, `AddApplication`/`AddInfrastructure`, middleware and dev auth guard in `src/UptimeX.Api/Program.cs`, `src/UptimeX.Api/appsettings.json`, `src/UptimeX.Api/appsettings.Development.json`
- [X] T022 Create the initial EF Core migration for `endpoints` and `endpoint_groups` tables/constraints/indexes/FK per `data-model.md` in `src/UptimeX.Infrastructure/Persistence/Migrations/`
- [X] T023 Create API integration test infrastructure: Testcontainers PostgreSQL fixture applying migrations, `WebApplicationFactory<Program>` with test authentication handler and helpers to create authenticated clients for two tenants in `tests/UptimeX.Api.IntegrationTests/Infrastructure/ApiWebApplicationFactory.cs`, `tests/UptimeX.Api.IntegrationTests/Infrastructure/DatabaseFixture.cs`, `tests/UptimeX.Api.IntegrationTests/Infrastructure/TestAuthHandler.cs`
- [X] T024 [P] Configure frontend test infrastructure (Vitest setup, MSW server lifecycle, base handlers) in `frontend/src/test/setup.ts`, `frontend/src/test/server.ts`, `frontend/src/test/handlers.ts`
- [X] T025 [P] Implement frontend app shell, providers and SaaS design tokens/global styles (header/nav, query client) in `frontend/src/main.tsx`, `frontend/src/app/App.tsx`, `frontend/src/app/providers.tsx`, `frontend/src/styles/tokens.css`, `frontend/src/styles/global.css`
- [X] T026 [P] Implement typed HTTP client with ProblemDetails parsing, JSON helpers, Bearer token support and Development-only headers from Vite env in `frontend/src/lib/http/client.ts`, `frontend/src/lib/http/problemDetails.ts`
- [X] T027 [P] Implement only reused small UI primitives with CSS Modules: `Button`, `TextField`, `Select`, `Modal`, `Badge`, `EmptyState`, `Toast` in `frontend/src/components/ui/Button.tsx`, `frontend/src/components/ui/TextField.tsx`, `frontend/src/components/ui/Select.tsx`, `frontend/src/components/ui/Modal.tsx`, `frontend/src/components/ui/Badge.tsx`, `frontend/src/components/ui/EmptyState.tsx`, `frontend/src/components/ui/Toast.tsx` and co-located `*.module.css` files

**Checkpoint**: Fundação pronta (Result pattern, banco, repositórios, auth, erros, test harness, shell e cliente HTTP) — user stories podem começar.

---

## Phase 3: User Story 1 - Cadastrar e consultar endpoints monitorados (Priority: P1) 🎯 MVP

**Goal**: Usuário autenticado cadastra endpoints com padrões ou configuração personalizada, consulta
lista paginada com busca/filtros e vê detalhes, com validações PT-BR e isolamento por tenant.

**Independent Test**: Criar endpoint padrão e personalizado, conferir defaults (300s/30s/[200]/ativo),
validar rejeições 400 com `errors`, listar com `search`/`isActive`/`groupId`/`ungrouped`/paginação,
consultar detalhe e confirmar 404 para outro tenant e 401 sem autenticação.

### Tests for User Story 1 ⚠️

> **NOTE: Write these tests FIRST and ensure they FAIL before T033–T040.**

- [X] T028 [P] [US1] Add domain tests for `Endpoint.Create` defaults, normalization, invalid values and Result failures in `tests/UptimeX.Domain.Tests/Entities/EndpointCreateTests.cs`
- [X] T029 [P] [US1] Add Application validator/handler tests for `CreateEndpoint` (defaults, validation failure `ErrorType.Validation`, group tenant validation, `IUnitOfWork.SaveChangesAsync` once) in `tests/UptimeX.Application.Tests/Endpoints/CreateEndpointTests.cs`
- [X] T030 [P] [US1] Add Application tests for `ListEndpoints` and `GetEndpointById` (tenant scoping, pagination/filter mapping, not found -> `ErrorType.NotFound`) in `tests/UptimeX.Application.Tests/Endpoints/ListAndGetEndpointsTests.cs`
- [X] T031 [P] [US1] Add API integration tests for `POST /api/v1/endpoints`, `GET /api/v1/endpoints`, `GET /api/v1/endpoints/{id}` per `contracts/openapi.yaml`: 201 + Location, defaults, 400 ProblemDetails, pagination/search/filter, 404 cross-tenant, 401 unauthenticated in `tests/UptimeX.Api.IntegrationTests/Endpoints/CreateAndQueryEndpointsTests.cs`
- [X] T032 [P] [US1] Add frontend tests for endpoint list (render, search, filter, pagination, empty state) and create form (defaults, validation errors, submit success) with MSW in `frontend/src/features/endpoints/pages/EndpointListPage.test.tsx`, `frontend/src/features/endpoints/pages/EndpointFormPage.test.tsx`
- [X] T033 [P] [US1] Add frontend tests for endpoint details success/404 states in `frontend/src/features/endpoints/pages/EndpointDetailsPage.test.tsx`

### Implementation for User Story 1

- [X] T034 [P] [US1] Implement endpoint DTOs and Create flow: `EndpointDto`, `EndpointGroupSummaryDto`, `CreateEndpointCommand`, FluentValidation `CreateEndpointValidator` (PT-BR messages per `data-model.md` fields), and concrete sealed `CreateEndpointHandler` returning `Result<EndpointDto>`, applying defaults from command, validating group belongs to tenant with `Error.Validation`, adding via repository and calling `IUnitOfWork.SaveChangesAsync` once in `src/UptimeX.Application/Endpoints/Dtos/EndpointDto.cs`, `src/UptimeX.Application/Endpoints/Dtos/EndpointGroupSummaryDto.cs`, `src/UptimeX.Application/Endpoints/Commands/CreateEndpoint/CreateEndpointCommand.cs`, `src/UptimeX.Application/Endpoints/Commands/CreateEndpoint/CreateEndpointValidator.cs`, `src/UptimeX.Application/Endpoints/Commands/CreateEndpoint/CreateEndpointHandler.cs`
- [X] T035 [P] [US1] Implement List/Get queries and concrete sealed handlers returning `Result<PagedResult<EndpointDto>>`/`Result<EndpointDto>` using tenant-scoped repository methods and not-found errors in `src/UptimeX.Application/Endpoints/Queries/ListEndpoints/ListEndpointsQuery.cs`, `src/UptimeX.Application/Endpoints/Queries/ListEndpoints/ListEndpointsHandler.cs`, `src/UptimeX.Application/Endpoints/Queries/GetEndpointById/GetEndpointByIdQuery.cs`, `src/UptimeX.Application/Endpoints/Queries/GetEndpointById/GetEndpointByIdHandler.cs`
- [X] T036 [US1] Register US1 handlers/validators in `src/UptimeX.Application/DependencyInjection.cs`; create `CreateEndpointRequest` contract and implement `EndpointsController` with `POST /api/v1/endpoints`, `GET /api/v1/endpoints` (page/pageSize/search/groupId/ungrouped/isActive with mutual-exclusion validation) and `GET /api/v1/endpoints/{id}` mapping via `ResultHttpExtensions` in `src/UptimeX.Api/Contracts/Endpoints/CreateEndpointRequest.cs`, `src/UptimeX.Api/Controllers/EndpointsController.cs`
- [X] T037 [P] [US1] Implement typed endpoints API client, Zod schema mirroring form rules, query keys and TanStack Query hooks for list/detail/create in `frontend/src/features/endpoints/api/endpointsApi.ts`, `frontend/src/features/endpoints/schemas/endpointSchema.ts`, `frontend/src/features/endpoints/hooks/useEndpoints.ts`
- [X] T038 [P] [US1] Implement SaaS endpoint list page with search input, active/group filters, pagination controls, status badges and empty state in `frontend/src/features/endpoints/pages/EndpointListPage.tsx`, `frontend/src/features/endpoints/components/EndpointFilters.tsx`
- [X] T039 [P] [US1] Implement endpoint creation page with React Hook Form + Zod, PT-BR field errors, defaults (300s/30s/[200]/active) and API ProblemDetails mapping in `frontend/src/features/endpoints/pages/EndpointFormPage.tsx`
- [X] T040 [P] [US1] Implement endpoint details page showing all configuration fields, group summary and loading/not-found states in `frontend/src/features/endpoints/pages/EndpointDetailsPage.tsx`
- [X] T041 [US1] Add frontend router with `/endpoints`, `/endpoints/new`, `/endpoints/:id` routes and navigation links to endpoints in `frontend/src/app/router.tsx`, `frontend/src/app/App.tsx`

**Checkpoint**: User Story 1 fully functional and independently testable (MVP).

---

## Phase 4: User Story 2 - Editar, ativar, desativar e excluir endpoints (Priority: P2)

**Goal**: Atualizar configuração com revalidação e preservação em caso de erro, alternar
monitoramento ativo/inativo sem excluir, excluir com confirmação e preservar histórico futuro.

**Independent Test**: Editar endpoint com sucesso e com payload inválido (configuração anterior
mantida), alternar `isActive` via PATCH, excluir via DELETE com confirmação na UI e confirmar que
some da lista/detalhe e retorna 404 para outro tenant.

### Tests for User Story 2 ⚠️

> **NOTE: Write these tests FIRST and ensure they FAIL before T046–T051.**

- [X] T042 [P] [US2] Add domain tests for `Endpoint.Update`, `SetActive` and `SoftDelete` success/failure/no-mutation behavior in `tests/UptimeX.Domain.Tests/Entities/EndpointLifecycleTests.cs`
- [X] T043 [P] [US2] Add Application tests for `UpdateEndpoint` (revalidation, invalid preserves previous, group tenant check) and `SetEndpointStatus` returning appropriate Result and calling `SaveChangesAsync` once in `tests/UptimeX.Application.Tests/Endpoints/UpdateAndStatusEndpointTests.cs`
- [X] T044 [P] [US2] Add Application tests for `DeleteEndpoint` (soft delete, not found, tenant isolation, history-safe semantics) in `tests/UptimeX.Application.Tests/Endpoints/DeleteEndpointTests.cs`
- [X] T045 [P] [US2] Add API integration tests for PUT update (200/400/404), PATCH status (200 and persisted inactive/active), DELETE (204, absent from list/GET, cross-tenant 404) per `contracts/openapi.yaml` in `tests/UptimeX.Api.IntegrationTests/Endpoints/UpdateAndDeleteEndpointsTests.cs`
- [X] T046 [P] [US2] Add frontend tests for edit page validation/submit, status toggle, delete confirmation cancel/confirm and cache refresh with MSW in `frontend/src/features/endpoints/pages/EndpointEditPage.test.tsx`, `frontend/src/features/endpoints/components/EndpointActions.test.tsx`

### Implementation for User Story 2

- [X] T047 [P] [US2] Implement `UpdateEndpointCommand`, validator and concrete sealed handler returning `Result<EndpointDto>`, applying all rules from `data-model.md` and calling repository update + `IUnitOfWork.SaveChangesAsync` once in `src/UptimeX.Application/Endpoints/Commands/UpdateEndpoint/UpdateEndpointCommand.cs`, `src/UptimeX.Application/Endpoints/Commands/UpdateEndpoint/UpdateEndpointValidator.cs`, `src/UptimeX.Application/Endpoints/Commands/UpdateEndpoint/UpdateEndpointHandler.cs`
- [X] T048 [P] [US2] Implement `SetEndpointStatusCommand` and `DeleteEndpointCommand` with validators and concrete sealed handlers returning `Result<EndpointDto>`/`Result` in `src/UptimeX.Application/Endpoints/Commands/SetEndpointStatus/SetEndpointStatusCommand.cs`, `src/UptimeX.Application/Endpoints/Commands/SetEndpointStatus/SetEndpointStatusHandler.cs`, `src/UptimeX.Application/Endpoints/Commands/DeleteEndpoint/DeleteEndpointCommand.cs`, `src/UptimeX.Application/Endpoints/Commands/DeleteEndpoint/DeleteEndpointHandler.cs`
- [X] T049 [US2] Register US2 handlers/validators in `src/UptimeX.Application/DependencyInjection.cs`; implement `PUT /api/v1/endpoints/{id}`, `PATCH /api/v1/endpoints/{id}/status`, `DELETE /api/v1/endpoints/{id}` with request contracts and Result mapping in `src/UptimeX.Api/Contracts/Endpoints/UpdateEndpointRequest.cs`, `src/UptimeX.Api/Contracts/Endpoints/EndpointStatusRequest.cs`, `src/UptimeX.Api/Controllers/EndpointsController.cs`
- [X] T050 [US2] Extend typed endpoints API client and TanStack Query mutations for update/status/delete with cache invalidation and ProblemDetails errors in `frontend/src/features/endpoints/api/endpointsApi.ts`, `frontend/src/features/endpoints/hooks/useEndpoints.ts`
- [X] T051 [P] [US2] Implement endpoint edit page reusing form, status toggle and delete confirmation modal (cancel keeps data, confirm calls delete, toast feedback) in `frontend/src/features/endpoints/pages/EndpointEditPage.tsx`, `frontend/src/features/endpoints/components/EndpointActions.tsx`, `frontend/src/features/endpoints/components/DeleteEndpointModal.tsx`
- [X] T052 [US2] Wire edit/toggle/delete actions into details page, add `/endpoints/:id/edit` route and navigation flows in `frontend/src/features/endpoints/pages/EndpointDetailsPage.tsx`, `frontend/src/app/router.tsx`

**Checkpoint**: User Stories 1 and 2 fully functional and independently testable.

---

## Phase 5: User Story 3 - Organizar endpoints por grupos (Priority: P3)

**Goal**: Criar/renomear/excluir grupos (projetos) com nome único por tenant, atribuir/mover
endpoints entre grupos e filtrar listagem por grupo ou "sem grupo", preservando endpoints ao
excluir grupo e contagem por grupo.

**Independent Test**: Criar grupos, atribuir/mover endpoint, filtrar por grupo e "sem grupo",
verificar contagem, rejeitar nome duplicado (409), excluir grupo e confirmar endpoints mantidos
sem grupo; confirmar isolamento entre tenants.

### Tests for User Story 3 ⚠️

> **NOTE: Write these tests FIRST and ensure they FAIL before T057–T063.**

- [X] T053 [P] [US3] Add domain tests for `EndpointGroup` name trim/normalization, description normalization, update validation and `Endpoint.ClearGroup` Result behavior in `tests/UptimeX.Domain.Tests/Entities/EndpointGroupTests.cs`
- [X] T054 [P] [US3] Add Application tests for `CreateGroup`/`ListGroup` (409 conflict on normalized duplicate, endpoint counts, tenant scoping) in `tests/UptimeX.Application.Tests/EndpointGroups/CreateAndListGroupsTests.cs`
- [X] T055 [P] [US3] Add Application tests for `UpdateGroup`/`DeleteGroup` (duplicate rename conflict, load endpoints + ClearGroup + remove group + single `SaveChangesAsync` transaction path) in `tests/UptimeX.Application.Tests/EndpointGroups/UpdateAndDeleteGroupsTests.cs`
- [X] T056 [P] [US3] Add API integration tests for `/api/v1/groups` CRUD, 409 `code: group_name_conflict`, counts, assign/move/remove group via endpoint PUT, delete group preserves endpoints with `group: null`, filter `groupId`/`ungrouped`, cross-tenant 404 and 401 per `contracts/openapi.yaml` in `tests/UptimeX.Api.IntegrationTests/Groups/GroupManagementTests.cs`
- [X] T057 [P] [US3] Add frontend tests for groups page (create/rename/delete with confirmation/counts/empty state) and endpoint group selector/filter including "Sem grupo" with MSW in `frontend/src/features/groups/pages/GroupsPage.test.tsx`, `frontend/src/features/endpoints/components/EndpointGroupField.test.tsx`

### Implementation for User Story 3

- [X] T058 [P] [US3] Add `ClearGroup()` returning `Result` and setting `GroupId` to null on `Endpoint` without violating invariants per `data-model.md` `Endpoint.GroupId` in `src/UptimeX.Domain/Entities/Endpoint.cs`
- [X] T059 [P] [US3] Implement group DTOs and Create/Update group command, FluentValidation validators (PT-BR) and concrete sealed handlers returning `Result<GroupDto>` with normalized-name conflict (`Error.Conflict("group_name_conflict")`) in `src/UptimeX.Application/EndpointGroups/Dtos/GroupDto.cs`, `src/UptimeX.Application/EndpointGroups/Commands/CreateGroup/CreateGroupCommand.cs`, `src/UptimeX.Application/EndpointGroups/Commands/CreateGroup/CreateGroupValidator.cs`, `src/UptimeX.Application/EndpointGroups/Commands/CreateGroup/CreateGroupHandler.cs`, `src/UptimeX.Application/EndpointGroups/Commands/UpdateGroup/UpdateGroupCommand.cs`, `src/UptimeX.Application/EndpointGroups/Commands/UpdateGroup/UpdateGroupValidator.cs`, `src/UptimeX.Application/EndpointGroups/Commands/UpdateGroup/UpdateGroupHandler.cs`
- [X] T060 [P] [US3] Implement `ListGroups` query/handler with pagination and `endpointCount`, plus `DeleteGroup` command/handler that loads group endpoints by tenant, calls `ClearGroup`, removes group and calls `IUnitOfWork.SaveChangesAsync` once in a single transaction in `src/UptimeX.Application/EndpointGroups/Queries/ListGroups/ListGroupsQuery.cs`, `src/UptimeX.Application/EndpointGroups/Queries/ListGroups/ListGroupsHandler.cs`, `src/UptimeX.Application/EndpointGroups/Commands/DeleteGroup/DeleteGroupCommand.cs`, `src/UptimeX.Application/EndpointGroups/Commands/DeleteGroup/DeleteGroupHandler.cs`
- [X] T061 [US3] Register group handlers/validators in `src/UptimeX.Application/DependencyInjection.cs`; implement `GroupsController` with `POST/GET/PUT/DELETE /api/v1/groups` and request contracts mapping Result to 201/200/204/400/404/409 per `contracts/openapi.yaml` in `src/UptimeX.Api/Contracts/Groups/CreateGroupRequest.cs`, `src/UptimeX.Api/Contracts/Groups/UpdateGroupRequest.cs`, `src/UptimeX.Api/Controllers/EndpointGroupsController.cs`
- [X] T062 [P] [US3] Implement groups API client, Zod schema, query keys, TanStack Query hooks and mutations invalidating groups/endpoints in `frontend/src/features/groups/api/groupsApi.ts`, `frontend/src/features/groups/schemas/groupSchema.ts`, `frontend/src/features/groups/hooks/useGroups.ts`
- [X] T063 [P] [US3] Implement groups page with list/counts, create/rename form modal, delete confirmation and empty state in `frontend/src/features/groups/pages/GroupsPage.tsx`, `frontend/src/features/groups/components/GroupFormModal.tsx`
- [X] T064 [US3] Integrate groups into endpoint UI: group field in create/edit form (`EndpointGroupField`), group badge in list/details, group filter including `ungrouped` in list, plus `/groups` route and nav link in `frontend/src/features/endpoints/components/EndpointGroupField.tsx`, `frontend/src/features/endpoints/pages/EndpointFormPage.tsx`, `frontend/src/features/endpoints/pages/EndpointListPage.tsx`, `frontend/src/features/endpoints/pages/EndpointDetailsPage.tsx`, `frontend/src/app/router.tsx`, `frontend/src/app/App.tsx`

**Checkpoint**: All user stories independently functional.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Verificação final de qualidade, contrato, performance, simplicidade, containers e
quickstart.

- [X] T065 [P] Add integration scale test seeding 1,000 endpoints for one tenant and verifying search/filter first page under 5 seconds (SC-007) in `tests/UptimeX.Api.IntegrationTests/Endpoints/EndpointsScaleTests.cs`
- [X] T066 [P] Add contract test asserting `/swagger/v1/swagger.json` exposes all paths, security and response codes from `specs/001-api-endpoint-management/contracts/openapi.yaml` in `tests/UptimeX.Api.IntegrationTests/Contracts/OpenApiContractTests.cs`
- [X] T067 Review and clean backend and frontend against `plan.md` simplicity guardrails and constitution v1.2.0: exactly six projects (Domain, Shared, Application, Infrastructure, API, Tests), `UptimeX.Shared` leaf with no references and only cross-layer primitives (`PagedResult<T>`), no MediatR/AutoMapper/generic repositories/Specification/domain events/pipelines/decorators/cache, only permitted interfaces (`IEndpointRepository`, `IEndpointGroupRepository`, `IUnitOfWork.SaveChangesAsync`, `ICurrentUser`), concrete sealed handlers, no expected-flow exceptions, no unused abstractions; files `UptimeX.sln`, `src/`, `frontend/package.json`, `frontend/src/`
- [X] T068 Run backend test suite with `dotnet test UptimeX.sln` and fix all failures including Result pattern, tenant isolation and Testcontainers integration tests in `UptimeX.sln`
- [X] T069 Run frontend checks `npm ci`, `npm test -- --run`, `npm run build` in `frontend/package.json` and fix all failures in `frontend/`
- [X] T070 Verify Docker/CI configuration: `docker compose config`, build `src/UptimeX.Api/Dockerfile` and `frontend/Dockerfile`, validate workflow YAML in `.github/workflows/ci.yml`, `docker-compose.yml`
- [X] T071 Execute validation scenarios from `specs/001-api-endpoint-management/quickstart.md` (API flows P1–P3, tenant isolation, validation table, UI flows, simplicity checklist) and record/confirm all SC-001–SC-007 pass against implemented endpoints in `specs/001-api-endpoint-management/quickstart.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: no dependencies — start immediately.
- **Foundational (Phase 2)**: depends on Setup — BLOCKS all user stories.
- **User Stories (Phases 3–5)**: depend on Foundational; can proceed in parallel if staffed, or
  sequentially P1 → P2 → P3.
  - **US1 (P1)** can start after Foundational and has no dependency on US2/US3.
  - **US2 (P2)** can start after Foundational; operates on endpoints created by US1 flows but its
    tests can seed endpoints directly.
  - **US3 (P3)** can start after Foundational; endpoint assignment relies on Endpoint fields from
    Foundational and update flow from US2 for moving endpoints via UI/API.
- **Polish (Phase 6)**: depends on all desired user stories being complete.

### Within Each User Story

- Write tests first, ensure they fail, then implement.
- Domain/Application before API controller before frontend integration.
- Models/validators before handlers; handlers before controllers; API/hooks before pages.
- Complete and independently validate one story before moving to next priority.

### Parallel Opportunities

- T002–T006 (Setup) can run in parallel after T001.
- T008–T013 can run in parallel after T007 (Result types) as applicable; T016/T017/T018/T019/T020
  can run in parallel once their prerequisites exist; T024–T027 are frontend foundational tasks
  that can run in parallel with backend foundational work.
- Per story, all `[P]` test tasks can run in parallel; independent frontend implementation
  tasks marked `[P]` can run in parallel; different stories can be developed by different people
  after Foundational.

---

## Parallel Example: User Story 1

```bash
# Tests in parallel:
Task: "Add domain tests for Endpoint.Create ... in tests/UptimeX.Domain.Tests/Entities/EndpointCreateTests.cs"
Task: "Add Application validator/handler tests for CreateEndpoint ... in tests/UptimeX.Application.Tests/Endpoints/CreateEndpointTests.cs"
Task: "Add API integration tests for POST/GET endpoints ... in tests/UptimeX.Api.IntegrationTests/Endpoints/CreateAndQueryEndpointsTests.cs"

# Implementation in parallel after tests:
Task: "Implement endpoint DTOs and Create flow ... in src/UptimeX.Application/Endpoints/..."
Task: "Implement List/Get queries ... in src/UptimeX.Application/Endpoints/Queries/..."
Task: "Implement typed endpoints API client, Zod schema and hooks ... in frontend/src/features/endpoints/..."
Task: "Implement endpoint list page ... in frontend/src/features/endpoints/pages/EndpointListPage.tsx"
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1 Setup.
2. Complete Phase 2 Foundational (blocking).
3. Complete Phase 3 US1 (cadastro, defaults, validação, listagem/busca/filtros, detalhes).
4. **STOP and VALIDATE**: run backend and frontend tests and US1 quickstart scenarios.
5. Demo/deploy MVP if ready.

### Incremental Delivery

1. Setup + Foundational → base pronta.
2. US1 → cadastro/consulta de endpoints (MVP).
3. US2 → edição, ativação/desativação e exclusão.
4. US3 → grupos, atribuição, contagem e filtros por grupo.
5. Polish → performance, OpenAPI, simplicidade, containers, CI e quickstart.

### Parallel Team Strategy

1. Time conclui Setup + Foundational junto.
2. Depois do checkpoint, dividir US1/US2/US3 entre desenvolvedores (respeitando dependência de US2
   para edição usada por US3 na UI) ou executar sequencialmente P1 → P2 → P3.

---

## Notes

- `[P]` tasks use different files and do not depend on incomplete tasks.
- Story labels `[US1]`, `[US2]`, `[US3]` map directly to `spec.md` user stories.
- Tests are required by the project constitution and must fail before implementation.
- All controlled fields are canonically defined in `data-model.md`; implementing tasks cite
  `data-model.md` and `Entity.field` (Endpoint and EndpointGroup fields covered in T010/T011/T012/T013).
- Keep code aligned with constitution v1.2.0: custom Result pattern, simple `IUnitOfWork`,
  `UptimeX.Shared` leaf for cross-layer primitives, no prohibited abstractions/dependencies.
- Commit after each task or logical group; stop at checkpoints to validate stories independently.
