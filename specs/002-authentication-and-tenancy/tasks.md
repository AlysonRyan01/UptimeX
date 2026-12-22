---
description: "Task list for Autenticação e Gestão de Usuários/Organizações implementation"
---

# Tasks: Autenticação e Gestão de Usuários/Organizações

**Input**: Design documents from `/specs/002-authentication-and-tenancy/`

**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/openapi.yaml, quickstart.md, `.specify/memory/constitution.md`

**Tests**: Obrigatórios pela constituição (Princípio V) e incluídos em todas as user stories.
Escrever os testes primeiro e confirmar que falham antes da implementação correspondente.

**Organization**: Tarefas agrupadas por user story. Os campos e restrições canônicas vivem em
`data-model.md`; as tarefas citam `data-model.md` e `Entity.field` em vez de duplicar regras. Na fase
Foundational as entidades nascem apenas com o formato dos dados persistidos; o comportamento (regras
e `Result`) é adicionado na história que o consome, depois dos testes.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: User story correspondente (`US1`, `US2`, `US3`, `US4`)
- Todas as tarefas incluem caminhos de arquivo exatos

## Path Conventions

- **Backend**: `src/`, `tests/` (seis projetos, sem projetos novos)
- **Frontend**: `frontend/src/`
- **Infraestrutura**: `docker-compose.yml`, `frontend/nginx.conf`, `.github/workflows/ci.yml`
- **Documentação**: `specs/002-authentication-and-tenancy/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Dependências, configuração e containers para a autenticação.

- [X] T001 Add NuGet packages: `Microsoft.Extensions.Identity.Core` and `Microsoft.IdentityModel.JsonWebTokens` (token issuing) in `src/UptimeX.Infrastructure/UptimeX.Infrastructure.csproj`; `Microsoft.Extensions.Logging.Abstractions` in `src/UptimeX.Application/UptimeX.Application.csproj` if not already transitive
- [X] T002 [P] Add configuration sections `Auth` (AccessTokenMinutes=15, RefreshTokenDays=7, RefreshReuseToleranceSeconds=10, ResetTokenMinutes=60, MaxFailedLoginAttempts=5, LockoutMinutes=15), `RateLimiting` (login/register 10 per minute, forgot 5 per 15 minutes), `Evolution` (Enabled, BaseUrl, ApiKey, Instance; ApiKey only by environment variable), `Frontend:BaseUrl` in `src/UptimeX.Api/appsettings.json` and `src/UptimeX.Api/appsettings.Development.json` (Development: `Evolution:Enabled=false`)
- [X] T003 [P] Update `docker-compose.yml`: add `Jwt__Issuer`, `Jwt__Audience`, `Jwt__Key`, `Frontend__BaseUrl`, `Evolution__*` to the API service and an `evolution-api` service under profile `whatsapp` (official image; confirm the exact environment variables against the official documentation of the pinned version); add `location /api/ { proxy_pass ... }` to `frontend/nginx.conf` so SPA and API share one origin (required by the `SameSite=Strict` refresh cookie)

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Result `Unauthorized`, formato das entidades, persistência, abstrações, infraestrutura de tokens e envio, proteção global das rotas e harness de testes que todas as histórias consomem.

**⚠️ CRITICAL**: Nenhuma user story pode começar antes desta fase estar completa.

- [X] T004 Add `ErrorType.Unauthorized`, `Error.Unauthorized(code, message)` and the 401 ProblemDetails mapping (with `code`) in `src/UptimeX.Domain/Common/ErrorType.cs`, `src/UptimeX.Domain/Common/Error.cs`, `src/UptimeX.Api/Extensions/ResultHttpExtensions.cs`
- [X] T005 [P] Extend Result pattern tests with `Unauthorized` creation, no-throw failure and 401 mapping in `tests/UptimeX.Domain.Tests/Common/ResultTests.cs`
- [X] T006 [P] Create `Organization` and `User` entities with persisted state only (private setters, private constructor, no behavior yet) for all fields in `data-model.md`: `Organization.Id`, `Organization.Name`, `Organization.CreatedAtUtc`, `Organization.UpdatedAtUtc`, `User.Id`, `User.OrganizationId`, `User.Name`, `User.Email`, `User.NormalizedEmail`, `User.WhatsAppNumber`, `User.PasswordHash`, `User.IsActive`, `User.FailedLoginCount`, `User.LockoutEndUtc`, `User.CreatedAtUtc`, `User.UpdatedAtUtc` in `src/UptimeX.Domain/Entities/Organization.cs`, `src/UptimeX.Domain/Entities/User.cs`
- [X] T007 [P] Create `Session` and `RefreshToken` entities with persisted state only for `data-model.md` fields `Session.Id`, `Session.UserId`, `Session.ExpiresAtUtc`, `Session.RevokedAtUtc`, `Session.CreatedAtUtc`, `RefreshToken.Id`, `RefreshToken.SessionId`, `RefreshToken.TokenHash`, `RefreshToken.ExpiresAtUtc`, `RefreshToken.UsedAtUtc`, `RefreshToken.CreatedAtUtc` in `src/UptimeX.Domain/Entities/Session.cs`, `src/UptimeX.Domain/Entities/RefreshToken.cs`
- [X] T008 [P] Create `PasswordResetToken` entity with persisted state only for `data-model.md` fields `PasswordResetToken.Id`, `PasswordResetToken.UserId`, `PasswordResetToken.TokenHash`, `PasswordResetToken.ExpiresAtUtc`, `PasswordResetToken.ConsumedAtUtc`, `PasswordResetToken.InvalidatedAtUtc`, `PasswordResetToken.CreatedAtUtc` in `src/UptimeX.Domain/Entities/PasswordResetToken.cs`
- [X] T009 [P] Define repository interfaces: `IUserRepository` (find by normalized email, find by id, email exists, add user, add organization), `ISessionRepository` (add session/refresh token, find refresh token by hash with session, revoke all sessions of user, `IsActiveAsync(sessionId, userId, now)` joining session and user), `IPasswordResetRepository` (add, find by hash with user, invalidate pending of user) in `src/UptimeX.Domain/Repositories/IUserRepository.cs`, `src/UptimeX.Domain/Repositories/ISessionRepository.cs`, `src/UptimeX.Domain/Repositories/IPasswordResetRepository.cs`
- [X] T010 [P] Create Application boundaries and helpers: `ICurrentUser.SessionId`, `IPasswordHasher` (`Hash`, `Verify`, `NeedsRehash`), `IAccessTokenIssuer`, `IPasswordResetNotifier`, `AuthOptions`, static `OpaqueToken` (256-bit base64url generation and SHA-256 hex hashing, BCL only), `UserDto`, `AuthResultDto` in `src/UptimeX.Application/Abstractions/ICurrentUser.cs`, `src/UptimeX.Application/Abstractions/IPasswordHasher.cs`, `src/UptimeX.Application/Abstractions/IAccessTokenIssuer.cs`, `src/UptimeX.Application/Abstractions/IPasswordResetNotifier.cs`, `src/UptimeX.Application/Auth/AuthOptions.cs`, `src/UptimeX.Application/Auth/OpaqueToken.cs`, `src/UptimeX.Application/Auth/Dtos/UserDto.cs`, `src/UptimeX.Application/Auth/Dtos/AuthResultDto.cs`
- [X] T011 [P] Add unit tests for `OpaqueToken` (length, uniqueness, deterministic SHA-256 hex of 64 chars, hash differs from token) in `tests/UptimeX.Application.Tests/Auth/OpaqueTokenTests.cs`
- [X] T012 [P] Configure EF Core mappings, checks and indexes exactly per `data-model.md` for `Organization.Name`, `User.Name`, `User.Email`, `User.NormalizedEmail` (unique), `User.WhatsAppNumber`, `User.PasswordHash`, `User.OrganizationId`, `Session.UserId`, `RefreshToken.TokenHash` (unique), `RefreshToken.UsedAtUtc` (concurrency token), `PasswordResetToken.TokenHash` (unique), `PasswordResetToken.UserId` in `src/UptimeX.Infrastructure/Persistence/Configurations/OrganizationConfiguration.cs`, `UserConfiguration.cs`, `SessionConfiguration.cs`, `RefreshTokenConfiguration.cs`, `PasswordResetTokenConfiguration.cs`
- [X] T013 Add the five `DbSet`s to `AppDbContext`, apply configurations and create the EF Core migration `AddAuthentication` (no foreign key from `Endpoints`/`EndpointGroups` to `organizations`, per plan) in `src/UptimeX.Infrastructure/Persistence/AppDbContext.cs`, `src/UptimeX.Infrastructure/Persistence/Migrations/`
- [X] T014 [P] Implement `UserRepository`, `SessionRepository` and `PasswordResetRepository` (tracked mutations, no `SaveChanges`) in `src/UptimeX.Infrastructure/Persistence/Repositories/UserRepository.cs`, `SessionRepository.cs`, `PasswordResetRepository.cs`
- [X] T015 [P] Implement `PasswordHasherAdapter` (PBKDF2 via framework `PasswordHasher`) and `JwtAccessTokenIssuer` (HS256, claims `sub`, `tenant_id`, `sid`, `jti`, issuer/audience/key from `Jwt:*`, lifetime from `AuthOptions`) in `src/UptimeX.Infrastructure/Security/PasswordHasherAdapter.cs`, `src/UptimeX.Infrastructure/Security/JwtAccessTokenIssuer.cs`
- [X] T016 [P] Implement WhatsApp delivery: typed `EvolutionApiClient` (confirm route, `apikey` header and body against the official documentation of the pinned Evolution version), `PasswordResetNotifier` (writes to an in-process `Channel<T>` and returns immediately) with a `BackgroundService` consumer (3 attempts, exponential wait, logs only outcome and never the text, number, link or API key), and `DevelopmentPasswordResetNotifier` (writes to `Console.Out`, not Serilog) in `src/UptimeX.Infrastructure/Notifications/EvolutionApiClient.cs`, `src/UptimeX.Infrastructure/Notifications/PasswordResetNotifier.cs`, `src/UptimeX.Infrastructure/Notifications/DevelopmentPasswordResetNotifier.cs`
- [X] T017 Register services in `src/UptimeX.Infrastructure/DependencyInjection.cs` (repositories, hasher, token issuer, notifier chosen by `Evolution:Enabled`, startup failure if `DevelopmentPasswordResetNotifier` is active outside Development) and bind `AuthOptions` in `src/UptimeX.Application/DependencyInjection.cs`
- [X] T018 Harden the API security baseline: `CurrentUser` reads only `tenant_id` (remove `org_id`/`sub` fallbacks) and exposes `SessionId`; JWT Bearer `OnTokenValidated` calls `ISessionRepository.IsActiveAsync` and fails with 401 when the session is revoked/expired or the user is inactive; add a fallback authorization policy requiring authenticated users globally, with `[AllowAnonymous]` only on auth routes; add `RefreshTokenCookie` helper (`uptimex_rt`, `HttpOnly`, `SameSite=Strict`, `Path=/api/v1/auth`, `Secure` on HTTPS) in `src/UptimeX.Api/Security/CurrentUser.cs`, `src/UptimeX.Api/Security/JwtAuthenticationExtensions.cs`, `src/UptimeX.Api/Security/RefreshTokenCookie.cs`, `src/UptimeX.Api/Program.cs`
- [X] T019 [P] Implement rate limiting by IP (policies `auth-credentials` and `auth-recovery`, 429 ProblemDetails with `code: rate_limited` and `Retry-After`, limits from configuration) and `ForwardedHeaders` support in `src/UptimeX.Api/Extensions/RateLimitingExtensions.cs`, `src/UptimeX.Api/Program.cs`
- [X] T020 Create integration harness with real JWT: `RealAuthWebApplicationFactory` (DevAuth off, test `Jwt:*`, `Evolution:Enabled=false`, in-memory capturing `IPasswordResetNotifier`, configurable rate limits), `AuthTestClient` helper (register, login, refresh with cookie container, bearer helpers for two tenants) and confirm `TestAuthHandler` emits `tenant_id` in `tests/UptimeX.Api.IntegrationTests/Infrastructure/RealAuthWebApplicationFactory.cs`, `tests/UptimeX.Api.IntegrationTests/Infrastructure/AuthTestClient.cs`, `tests/UptimeX.Api.IntegrationTests/Infrastructure/TestAuthHandler.cs`
- [X] T021 [P] Add frontend auth test infrastructure (MSW handlers for `/api/v1/auth/*`, helper to render the app with a signed-in or signed-out session) in `frontend/src/test/handlers.ts`, `frontend/src/test/renderApp.tsx`

**Checkpoint**: Fundação pronta — user stories podem começar.

---

## Phase 3: User Story 1 - Criar conta e entrar no sistema (Priority: P1) 🎯 MVP

**Goal**: Visitante cria conta (com organização e WhatsApp), entra com e-mail e senha, com política de senha, bloqueio e limite de tentativas, e o navegador protege as rotas.

**Independent Test**: Cadastrar duas contas, entrar com cada uma, ver 401 sem token, cookie de refresh definido, bloqueio após 5 falhas e redirecionamento ao login no navegador.

### Tests for User Story 1 ⚠️

> **NOTE: Write these tests FIRST and ensure they FAIL before T027–T033.**

- [X] T022 [P] [US1] Add domain tests for `Organization.Create`, `User.Register` (name/e-mail/WhatsApp normalization and validation per `data-model.md` `User.Name`, `User.Email`, `User.NormalizedEmail`, `User.WhatsAppNumber`), `RegisterFailedLogin`, `RegisterSuccessfulLogin`, `IsLockedOut`, `Session.Start`, `RefreshToken.Issue` in `tests/UptimeX.Domain.Tests/Entities/UserRegistrationTests.cs`, `tests/UptimeX.Domain.Tests/Entities/UserLockoutTests.cs`
- [X] T023 [P] [US1] Add Application tests for `RegisterHandler` (success creates organization, user, session, refresh token with one `SaveChangesAsync`; duplicate e-mail in any casing → `Conflict` `email_already_registered`; password policy 10–128 and whitespace-only; invalid WhatsApp; organization name default) in `tests/UptimeX.Application.Tests/Auth/RegisterTests.cs`
- [X] T024 [P] [US1] Add Application tests for `LoginHandler` and `GetMeHandler` (success resets counter; wrong password, unknown e-mail, locked and inactive account all return the same `Unauthorized` `invalid_credentials`; unknown e-mail still calls the hasher; lockout after 5 failures for 15 minutes; rehash when `NeedsRehash`) in `tests/UptimeX.Application.Tests/Auth/LoginAndMeTests.cs`
- [X] T025 [P] [US1] Add API integration tests for `POST /auth/register`, `POST /auth/login`, `GET /auth/me` per `contracts/openapi.yaml`: 201/200 with `uptimex_rt` cookie flags, 400 errors per field, 409, uniform 401, lockout, 429 rate limit, `/endpoints` without token → 401, no password/hash in responses in `tests/UptimeX.Api.IntegrationTests/Auth/RegisterAndLoginTests.cs`
- [X] T026 [P] [US1] Add frontend tests for LoginPage and RegisterPage (field errors, WhatsApp validation, submit success, generic invalid-credentials message, redirect back to the originally requested route) and RequireAuth (redirect to `/entrar`, redirect away from `/entrar` when signed in) in `frontend/src/features/auth/pages/LoginPage.test.tsx`, `frontend/src/features/auth/pages/RegisterPage.test.tsx`, `frontend/src/features/auth/RequireAuth.test.tsx`

### Implementation for User Story 1

- [X] T027 [US1] Implement behavior returning `Result` without mutating on failure: `Organization.Create`, `User.Register` (rules from `data-model.md` `User.Name`, `User.Email`, `User.NormalizedEmail`, `User.WhatsAppNumber`), `User.RegisterFailedLogin`, `User.RegisterSuccessfulLogin`, `User.IsLockedOut`, `Session.Start`, `RefreshToken.Issue` in `src/UptimeX.Domain/Entities/Organization.cs`, `src/UptimeX.Domain/Entities/User.cs`, `src/UptimeX.Domain/Entities/Session.cs`, `src/UptimeX.Domain/Entities/RefreshToken.cs`
- [X] T028 [P] [US1] Implement `RegisterCommand`, FluentValidation `RegisterValidator` (PT-BR messages, password policy, WhatsApp format) and sealed `RegisterHandler` returning `Result<AuthResultDto>` (organization + user + session + first refresh token, one `SaveChangesAsync`, issues access token) in `src/UptimeX.Application/Auth/Commands/Register/RegisterCommand.cs`, `RegisterValidator.cs`, `RegisterHandler.cs`
- [X] T029 [P] [US1] Implement `LoginCommand`/`LoginHandler` (uniform `Unauthorized`, dummy hash verification for unknown e-mail, lockout, rehash, new session) and `GetMeQuery`/`GetMeHandler` in `src/UptimeX.Application/Auth/Commands/Login/LoginCommand.cs`, `LoginHandler.cs`, `src/UptimeX.Application/Auth/Queries/GetMe/GetMeQuery.cs`, `GetMeHandler.cs`
- [X] T030 [US1] Register US1 handlers/validators in `src/UptimeX.Application/DependencyInjection.cs`; create request contracts and `AuthController` with `POST /api/v1/auth/register`, `POST /api/v1/auth/login`, `GET /api/v1/auth/me` (anonymous for the first two, rate-limit policy `auth-credentials`, refresh cookie set, `AuthResultDto` body without the refresh token) in `src/UptimeX.Api/Contracts/Auth/RegisterRequest.cs`, `src/UptimeX.Api/Contracts/Auth/LoginRequest.cs`, `src/UptimeX.Api/Controllers/AuthController.cs`
- [X] T031 [P] [US1] Implement typed auth API client, Zod schemas mirroring the form rules (name, e-mail, WhatsApp, password 10–128) and `AuthProvider`/`useAuth` (Context holding the in-memory access token via `setAuthToken` and the user; login/register actions; `VITE_DEV_AUTH` bypass only when `import.meta.env.DEV`) in `frontend/src/features/auth/api/authApi.ts`, `frontend/src/features/auth/schemas/authSchemas.ts`, `frontend/src/features/auth/AuthProvider.tsx`, `frontend/src/features/auth/useAuth.ts`
- [X] T032 [P] [US1] Implement `LoginPage` and `RegisterPage` with React Hook Form + Zod, PT-BR messages, ProblemDetails mapping (including `email_already_registered`) and CSS Modules in `frontend/src/features/auth/pages/LoginPage.tsx`, `frontend/src/features/auth/pages/RegisterPage.tsx`, `frontend/src/features/auth/pages/AuthPages.module.css`
- [X] T033 [US1] Implement `RequireAuth` guard and public/protected route structure (`/entrar`, `/cadastro` public; all existing routes protected; signed-in users redirected away from public auth routes) and show the user name and organization in the header in `frontend/src/features/auth/RequireAuth.tsx`, `frontend/src/app/router.tsx`, `frontend/src/app/App.tsx`, `frontend/src/app/providers.tsx`

**Checkpoint**: User Story 1 funcional e testável de forma independente (MVP de acesso).

---

## Phase 4: User Story 4 - Isolamento entre organizações dos recursos existentes (Priority: P1)

**Goal**: Todos os endpoints e grupos existentes passam a ser isolados pela organização da sessão real, sem aceitar tenant do cliente e sem mecanismo de dev em produção.

**Independent Test**: Duas organizações com tokens reais tentam todas as operações sobre recursos uma da outra e recebem 404; cabeçalhos de dev e tenant no corpo não têm efeito.

### Tests for User Story 4 ⚠️

> **NOTE: Write these tests FIRST and ensure they FAIL before T036–T038.**

- [X] T034 [P] [US4] Add API integration tests with real JWTs for tenant A vs B on every operation and resource: list, get, update, status, delete of endpoints; list, update, delete of groups; assign a foreign group to an endpoint → generic 400; each foreign access returns a response identical to a non-existent id (404) in `tests/UptimeX.Api.IntegrationTests/Isolation/CrossTenantAccessTests.cs`
- [X] T035 [P] [US4] Add API integration tests: `X-Dev-Tenant-Id`/`X-Dev-User-Id` grant nothing when DevAuth is disabled; `tenantId` in body, query or headers is ignored; token without `tenant_id` → 401; inactive user's still-valid access token → 401; DevAuth enabled outside Development fails startup in `tests/UptimeX.Api.IntegrationTests/Isolation/TenantSourceAndDevAuthTests.cs`

### Implementation for User Story 4

- [X] T036 [US4] Audit and fix existing handlers, repositories and request contracts so the tenant comes only from `ICurrentUser.TenantId` (no tenant field in `src/UptimeX.Api/Contracts/**`, every repository call scoped) in `src/UptimeX.Application/Endpoints/`, `src/UptimeX.Application/EndpointGroups/`, `src/UptimeX.Api/Contracts/`, `src/UptimeX.Api/Controllers/EndpointsController.cs`, `src/UptimeX.Api/Controllers/EndpointGroupsController.cs`
- [X] T037 [US4] Make unauthenticated responses uniform: 401 ProblemDetails for missing, malformed, adulterated, expired or revoked tokens via JWT bearer events (distinct from 404) and keep the `DevAuth` startup guard intact in `src/UptimeX.Api/Security/JwtAuthenticationExtensions.cs`
- [X] T038 [US4] Update the existing 001 integration tests that depended on the removed `sub`/`org_id` tenant fallback so they still pass in `tests/UptimeX.Api.IntegrationTests/Endpoints/`, `tests/UptimeX.Api.IntegrationTests/Groups/`

**Checkpoint**: US1 e US4 completas — acesso real e isolamento comprovado.

---

## Phase 5: User Story 2 - Manter a sessão e sair com segurança (Priority: P2)

**Goal**: Renovação transparente com rotação, detecção de reuso, logout por dispositivo e invalidação imediata do access token.

**Independent Test**: Entrar, renovar (token anterior deixa de valer), reusar token antigo (sessão revogada), reusar dentro de 10 s (sem revogar), sair (refresh e access token falham, outro dispositivo segue válido).

### Tests for User Story 2 ⚠️

> **NOTE: Write these tests FIRST and ensure they FAIL before T043–T047.**

- [X] T039 [P] [US2] Add domain tests for `Session.Rotate`/`Revoke` rules table in `data-model.md` (`RefreshToken.TokenHash`, `RefreshToken.ExpiresAtUtc`, `RefreshToken.UsedAtUtc`, `Session.ExpiresAtUtc`, `Session.RevokedAtUtc`): unknown, expired, revoked, used ≤ 10 s, used > 10 s revokes session, active rotates and extends in `tests/UptimeX.Domain.Tests/Entities/SessionRotationTests.cs`
- [X] T040 [P] [US2] Add Application tests for `RefreshHandler` and `LogoutHandler` (`invalid_refresh_token` uniform, single `SaveChangesAsync`, logout idempotent, only the current session revoked) in `tests/UptimeX.Application.Tests/Auth/RefreshAndLogoutTests.cs`
- [X] T041 [P] [US2] Add API integration tests for `POST /auth/refresh` and `POST /auth/logout`: rotation, old cookie rejected, reuse > 10 s revokes session and invalidates the current access token, reuse ≤ 10 s keeps the session, concurrent refresh with the same cookie yields at most one success, logout clears cookie and keeps another device's session valid, expired access token still allows logout in `tests/UptimeX.Api.IntegrationTests/Auth/RefreshAndLogoutTests.cs`
- [X] T042 [P] [US2] Add frontend tests: HTTP client single-flight refresh and one retry on 401, failed refresh clears session and redirects to `/entrar`, session restored on page load through refresh, header "Sair" calls logout and returns to login in `frontend/src/lib/http/client.test.ts`, `frontend/src/features/auth/AuthProvider.test.tsx`

### Implementation for User Story 2

- [X] T043 [US2] Implement `Session.Rotate` (applying the data-model rules and a configurable tolerance) and `Session.Revoke` returning `Result` in `src/UptimeX.Domain/Entities/Session.cs`, `src/UptimeX.Domain/Entities/RefreshToken.cs`
- [X] T044 [P] [US2] Implement `RefreshCommand`/`RefreshHandler` (hash cookie value, load token with session, rotate, issue new access token; revoke in the same unit of work when reuse is outside the tolerance) and `LogoutCommand`/`LogoutHandler` in `src/UptimeX.Application/Auth/Commands/Refresh/RefreshCommand.cs`, `RefreshHandler.cs`, `src/UptimeX.Application/Auth/Commands/Logout/LogoutCommand.cs`, `LogoutHandler.cs`
- [X] T045 [US2] Register handlers and add `POST /api/v1/auth/refresh` and `POST /api/v1/auth/logout` (cookie only, anonymous, clear cookie on 401/logout, handle optimistic-concurrency conflicts as `Unauthorized`) in `src/UptimeX.Application/DependencyInjection.cs`, `src/UptimeX.Api/Controllers/AuthController.cs`
- [X] T046 [P] [US2] Implement transparent refresh in the HTTP client (Bearer from memory, same-origin credentials, shared in-flight refresh promise, single retry, unauthorized callback) in `frontend/src/lib/http/client.ts`
- [X] T047 [US2] Extend `AuthProvider` with silent session restore on load (`refresh` then `GET /auth/me`), logout action, and add the "Sair" button to the header in `frontend/src/features/auth/AuthProvider.tsx`, `frontend/src/app/App.tsx`

**Checkpoint**: US1, US4 e US2 funcionais.

---

## Phase 6: User Story 3 - Recuperar e redefinir a senha (Priority: P3)

**Goal**: Recuperação por e-mail da conta com link de uso único enviado por WhatsApp, redefinição que revoga todas as sessões.

**Independent Test**: Solicitar recuperação (resposta idêntica para conta existente ou não), usar o link recebido, entrar com a nova senha, e ver que link reutilizado, expirado ou substituído falha.

### Tests for User Story 3 ⚠️

> **NOTE: Write these tests FIRST and ensure they FAIL before T053–T057.**

- [X] T048 [P] [US3] Add domain tests for `PasswordResetToken.Issue`, `Consume`, `Invalidate` and pending/expired state per `data-model.md` `PasswordResetToken.ExpiresAtUtc`, `PasswordResetToken.ConsumedAtUtc`, `PasswordResetToken.InvalidatedAtUtc`, and `User.ChangePasswordHash` (also clears lockout) in `tests/UptimeX.Domain.Tests/Entities/PasswordResetTokenTests.cs`
- [X] T049 [P] [US3] Add Application tests for `ForgotPasswordHandler` (same success for existing and unknown e-mail, previous pending invalidated, notifier called once with number and `#token=` link only for existing accounts, nothing about delivery in the result) and `ResetPasswordHandler` (consumes, new hash, revokes all sessions of the user, password policy, invalid/used/expired/replaced token → `Validation` on `token`, single `SaveChangesAsync`) in `tests/UptimeX.Application.Tests/Auth/ForgotAndResetPasswordTests.cs`
- [X] T050 [P] [US3] Add tests for `EvolutionApiClient` and the queue consumer with a stub `HttpMessageHandler`: sends number/text with `apikey`, retries up to 3 times, a delivery failure never reaches the caller, and logs never contain text, number, link or API key in `tests/UptimeX.Api.IntegrationTests/Notifications/PasswordResetNotificationTests.cs`
- [X] T051 [P] [US3] Add API integration tests for `POST /auth/password/forgot` and `/auth/password/reset`: identical 202 and similar response time for existing and unknown e-mails, message captured only for the existing account and sent to its WhatsApp number (no e-mail), reset works once, second use/expired (advance `TimeProvider`)/replaced token → 400 `token`, old sessions and access tokens rejected after reset, new password logs in, 429 rate limit in `tests/UptimeX.Api.IntegrationTests/Auth/PasswordRecoveryTests.cs`
- [X] T052 [P] [US3] Add frontend tests for ForgotPasswordPage (always the same confirmation) and ResetPasswordPage (reads `#token`, removes it from the address bar, field errors, success redirects to login, invalid token message) in `frontend/src/features/auth/pages/ForgotPasswordPage.test.tsx`, `frontend/src/features/auth/pages/ResetPasswordPage.test.tsx`

### Implementation for User Story 3

- [X] T053 [US3] Implement `PasswordResetToken.Issue/Consume/Invalidate` and `User.ChangePasswordHash` returning `Result` in `src/UptimeX.Domain/Entities/PasswordResetToken.cs`, `src/UptimeX.Domain/Entities/User.cs`
- [X] T054 [P] [US3] Implement `ForgotPasswordCommand`/validator/handler (invalidate pending, issue token, commit, then enqueue the WhatsApp message with link `{Frontend:BaseUrl}/redefinir-senha#token=...`; always success) and `ResetPasswordCommand`/validator/handler (policy, consume, change hash, revoke all sessions in one unit of work) in `src/UptimeX.Application/Auth/Commands/ForgotPassword/ForgotPasswordCommand.cs`, `ForgotPasswordValidator.cs`, `ForgotPasswordHandler.cs`, `src/UptimeX.Application/Auth/Commands/ResetPassword/ResetPasswordCommand.cs`, `ResetPasswordValidator.cs`, `ResetPasswordHandler.cs`
- [X] T055 [US3] Register handlers and add `POST /api/v1/auth/password/forgot` (202) and `POST /api/v1/auth/password/reset` (204) with request contracts and rate-limit policy `auth-recovery` in `src/UptimeX.Application/DependencyInjection.cs`, `src/UptimeX.Api/Contracts/Auth/ForgotPasswordRequest.cs`, `src/UptimeX.Api/Contracts/Auth/ResetPasswordRequest.cs`, `src/UptimeX.Api/Controllers/AuthController.cs`
- [X] T056 [P] [US3] Implement `ForgotPasswordPage` and `ResetPasswordPage` (token from `location.hash`, cleared with `history.replaceState`, `<meta name="referrer" content="no-referrer">` on the page) and API client calls in `frontend/src/features/auth/pages/ForgotPasswordPage.tsx`, `frontend/src/features/auth/pages/ResetPasswordPage.tsx`, `frontend/src/features/auth/api/authApi.ts`
- [X] T057 [US3] Add public routes `/recuperar-senha` and `/redefinir-senha` and the "Esqueci minha senha" link on the login page in `frontend/src/app/router.tsx`, `frontend/src/features/auth/pages/LoginPage.tsx`

**Checkpoint**: Todas as user stories funcionais e independentes.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Eventos de segurança, contrato, higiene de logs, simplicidade, containers e quickstart.

- [X] T058 Add structured Serilog security events with correlation id and no secrets (register, login success/failure, lockout, logout, refresh denied/reuse detected, recovery requested/completed, WhatsApp delivery failed) using `ILogger<T>` in `src/UptimeX.Application/Auth/Commands/`, `src/UptimeX.Infrastructure/Notifications/PasswordResetNotifier.cs`
- [X] T059 [P] Add a log-hygiene test that runs every auth flow with a capturing Serilog sink and asserts no password, token, refresh cookie, reset link, WhatsApp number or `apikey` appears (SC-007) in `tests/UptimeX.Api.IntegrationTests/Auth/LogHygieneTests.cs`
- [X] T060 [P] Add a contract test asserting `/swagger/v1/swagger.json` exposes all auth paths, security schemes, cookie behavior and response codes from `specs/002-authentication-and-tenancy/contracts/openapi.yaml` in `tests/UptimeX.Api.IntegrationTests/Contracts/AuthOpenApiContractTests.cs`
- [X] T061 Review backend and frontend against `plan.md` guardrails and constitution v1.2.0: still six projects, only the six new interfaces in the plan, no ASP.NET Identity tables/`UserManager`, no MediatR/AutoMapper/generic repository/cache, sealed concrete handlers, no expected-flow exceptions, no Redux/Zustand; files `src/`, `frontend/src/`
- [X] T062 Propose the PATCH amendment 1.2.1 documenting `Unauthorized` among expected `Result` errors (and the 401 mapping) in `.specify/memory/constitution.md` through `/speckit-constitution`
- [X] T063 Run backend tests with `dotnet test UptimeX.sln` and fix all failures (including all 001 suites)
- [X] T064 Run frontend checks `npm ci`, `npm test -- --run`, `npm run build` in `frontend/package.json` and fix all failures
- [X] T065 Verify Docker/CI: `docker compose config`, `docker compose --profile whatsapp config`, build `src/UptimeX.Api/Dockerfile` and `frontend/Dockerfile`, confirm nginx `/api` proxy and CI workflow env (`Jwt__Key` for tests) in `docker-compose.yml`, `frontend/nginx.conf`, `.github/workflows/ci.yml`
- [ ] T066 Execute the scenarios of `specs/002-authentication-and-tenancy/quickstart.md` (A1–A14, isolation, UI) including one real WhatsApp delivery through the Evolution container, and record SC-001–SC-009 results in `specs/002-authentication-and-tenancy/quickstart.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências.
- **Foundational (Phase 2)**: depende de Setup — BLOQUEIA todas as histórias.
- **US1 (P1)** e **US4 (P1)**: dependem de Foundational. Os testes da US4 usam tokens reais gerados pelo cadastro/login da US1 (T030), então a US4 vem depois da US1.
- **US2 (P2)**: depende de US1 (sessão e cookie criados no login/cadastro).
- **US3 (P3)**: depende de Foundational; as asserções de sessões revogadas dependem de US1 e US2.
- **Polish (Phase 7)**: depende das histórias desejadas.

### Within Each User Story

- Testes primeiro (devem falhar), depois Domain → Application → API → frontend.
- T027 antes de T028/T029; T030 depende de T028/T029; T033 depende de T031/T032.
- Tarefas que editam o mesmo arquivo (`AuthController.cs`, `DependencyInjection.cs`, `router.tsx`, `AuthProvider.tsx`, `authApi.ts`, `User.cs`, `Session.cs`) não rodam em paralelo entre si.

### Parallel Opportunities

- T002–T003 em Setup; T005–T012, T014–T016, T019 e T021 em Foundational, respeitando T004 e T013.
- Todos os testes `[P]` de cada história; implementação backend e frontend de uma história em paralelo depois de o contrato estar definido no `contracts/openapi.yaml`.
- US3 pode ser desenvolvida em paralelo com US2 depois do Foundational, exceto as asserções de sessão revogada.

---

## Parallel Example: User Story 1

```bash
# Testes em paralelo:
Task: "Add domain tests for Organization.Create, User.Register ... in tests/UptimeX.Domain.Tests/Entities/"
Task: "Add Application tests for RegisterHandler ... in tests/UptimeX.Application.Tests/Auth/RegisterTests.cs"
Task: "Add API integration tests for register/login/me ... in tests/UptimeX.Api.IntegrationTests/Auth/RegisterAndLoginTests.cs"
Task: "Add frontend tests for LoginPage and RegisterPage ... in frontend/src/features/auth/pages/"

# Implementação em paralelo depois de T027:
Task: "Implement RegisterCommand/Validator/Handler ... in src/UptimeX.Application/Auth/Commands/Register/"
Task: "Implement LoginCommand/Handler and GetMe ... in src/UptimeX.Application/Auth/"
Task: "Implement typed auth API client, schemas and AuthProvider ... in frontend/src/features/auth/"
Task: "Implement LoginPage and RegisterPage ... in frontend/src/features/auth/pages/"
```

---

## Implementation Strategy

### MVP First (US1 + US4)

1. Setup → Foundational.
2. US1 (cadastro, login, rotas protegidas) e US4 (isolamento com tokens reais): ambas P1 e juntas formam o primeiro incremento seguro, pois substituem o stub de dev por identidade real.
3. **PARAR e VALIDAR**: `dotnet test`, testes do frontend e cenários A1–A6 + isolamento do quickstart.

### Incremental Delivery

1. Setup + Foundational → base pronta.
2. US1 + US4 → acesso real e isolamento (MVP).
3. US2 → sessão renovável e logout seguro.
4. US3 → recuperação de senha por WhatsApp.
5. Polish → eventos de segurança, contrato, containers, quickstart e emenda da constituição.

---

## Notes

- `[P]` indica arquivos diferentes e nenhuma dependência de tarefa incompleta.
- Rótulos `[US1]`–`[US4]` mapeiam para `spec.md`.
- Campos com restrições estão definidos em `data-model.md`; tarefas citam `Entity.field`.
- Itens a confirmar na implementação: rota/cabeçalho/corpo da Evolution API e variáveis do container (T003, T016, T066).
- Manter o código alinhado à constituição v1.2.0 e aos guardrails do plano.
- Commit após cada tarefa ou grupo lógico.
