---
description: "Tasks: Dashboard da Organização em Tempo Real"
---

# Tasks: Dashboard da Organização em Tempo Real

**Input**: `specs/006-dashboard/` (plan.md, spec.md, research.md, data-model.md, contracts/, design.md, quickstart.md)

**Tests**: incluídos (constituição, princípio V). Escreva os testes de cada história antes da implementação e veja-os falhar.

**Convenções**: mensagens ao usuário em PT-BR; classes `sealed`; Result pattern; CSS Modules; nenhuma biblioteca de UI.

**Execução (2026-12-23)**: no backend, os testes foram escritos depois da implementação (a etapa "ver falhar" não foi cumprida).

## Phase 1: Setup

- [X] T001 [P] Adicionar `Microsoft.AspNetCore.SignalR.StackExchangeRedis` e `<FrameworkReference Include="Microsoft.AspNetCore.App" />` em `src/UptimeX.Infrastructure/UptimeX.Infrastructure.csproj`
- [X] T002 [P] Adicionar `Testcontainers.Redis` e `Microsoft.AspNetCore.SignalR.Client` em `tests/UptimeX.Api.IntegrationTests/UptimeX.Api.IntegrationTests.csproj`
- [X] T003 [P] Instalar `@microsoft/signalr` em `frontend/package.json` e `frontend/package-lock.json`
- [X] T004 [P] Adicionar o serviço `redis` (imagem alpine, healthcheck, perfil `full`), `Redis__ConnectionString: redis:6379` e a dependência da `api` em `docker-compose.yml`; adicionar `"Redis": { "ConnectionString": "" }` em `src/UptimeX.Api/appsettings.json`

## Phase 2: Foundational (identidade visual e layout)

**Bloqueia as histórias de interface.** Valores e estrutura em `specs/006-dashboard/design.md`.

- [X] T005 [P] Copiar DM Sans (Regular, Medium, Bold) e `OFL.txt` de `C:\Users\alyso\Downloads\horizon-next-v1.0.0\public\fonts\dm-sans` para `frontend/src/assets/fonts/dm-sans/` e declarar `@font-face` em `frontend/src/styles/global.css`
- [X] T006 [P] Trocar os valores de `frontend/src/styles/tokens.css` pelos tokens de `design.md` (manter os nomes das variáveis; adicionar as de texto escuro, sombra de cartão, raio 20px e largura do menu)
- [X] T007 [P] Criar ícones SVG próprios (dashboard, endpoints, grupos, incidentes, notificações, menu, fechar, relógio, check, alerta) em `frontend/src/components/ui/Icons.tsx`
- [X] T008 Escrever testes do layout (itens de navegação, item ativo, gaveta abre/fecha e fecha ao navegar, "Sair", telas anônimas sem menu) em `frontend/src/app/AppShell.test.tsx`
- [X] T009 Criar `frontend/src/app/Sidebar.tsx`, `Topbar.tsx`, `AppShell.tsx` e respectivos `.module.css` (menu fixo ~300px; gaveta abaixo de 1200px) e usar o `AppShell` em `frontend/src/app/App.tsx`, removendo o cabeçalho antigo de `App.module.css` (depende de T006, T007, T008)

**Checkpoint**: telas existentes funcionam dentro do novo layout; `npm test` passa.

## Phase 3: User Story 1 - Situação geral (P1) 🎯 MVP

**Goal**: página inicial com contagens, disponibilidade e tempo médio por período.

**Independent Test**: com dados conhecidos, cada indicador de `GET /api/v1/dashboard` e da tela bate com o cálculo esperado.

### Testes

- [X] T010 [P] [US1] Testes do handler (período padrão e inválido `DashboardDto.period`, contagens `DashboardDto.endpoints`, `availabilityPercent` e `averageResponseTimeMs` nulos sem dados — ver `data-model.md`) com repositórios em memória em `tests/UptimeX.Application.Tests/Dashboard/GetDashboardHandlerTests.cs`
- [X] T011 [P] [US1] Testes de integração da rota contra `contracts/openapi.yaml`: valores de referência em 24h/7d/30d, excluídos fora, pausados, 400 em `period` inválido, igualdade com `/api/v1/incidents/availability` em `tests/UptimeX.Api.IntegrationTests/Dashboard/DashboardQueryTests.cs`
- [X] T012 [P] [US1] Testes da página (cartões, "Sem dados", troca de período, estado vazio, carregamento, erro com nova tentativa) em `frontend/src/features/dashboard/pages/DashboardPage.test.tsx`, com handler MSW em `frontend/src/test/handlers.ts`

### Implementação

- [X] T013 [P] [US1] Criar `DashboardDto` e tipos aninhados, campos conforme `data-model.md` `DashboardDto.generatedAtUtc`, `.period`, `.from`, `.to`, `.endpoints`, `.availabilityPercent`, `.averageResponseTimeMs`, `.activeIncidentCount`, `.activeIncidents`, `.recentChecks`, em `src/UptimeX.Application/Dashboard/Dtos/DashboardDto.cs`
- [X] T014 [P] [US1] Mover o cálculo da média da organização para `AvailabilityMath` (público dentro do assembly) e reutilizá-lo em `GetOrganizationAvailabilityHandler` em `src/UptimeX.Application/Incidents/Queries/GetAvailability/GetAvailabilityHandlers.cs`, sem mudar o comportamento
- [X] T015 [US1] Adicionar contagem por estado em `src/UptimeX.Domain/Repositories/IEndpointRepository.cs` e `src/UptimeX.Infrastructure/Persistence/Repositories/EndpointRepository.cs`, com a mesma regra do filtro de estado já existente nesse repositório, e atualizar os dublês em `tests/UptimeX.Application.Tests/`
- [X] T016 [US1] Adicionar tempo médio de resposta da organização (só endpoints não excluídos, período `from`/`to`) em `src/UptimeX.Domain/Repositories/ICheckResultRepository.cs`, `src/UptimeX.Infrastructure/Persistence/Repositories/CheckResultRepository.cs` e dublês de teste
- [X] T017 [US1] Criar o índice `IX_check_results_tenant_started` (research R9) em `src/UptimeX.Infrastructure/Persistence/Configurations/CheckResultConfiguration.cs` e gerar a migração `AddDashboardIndex` em `src/UptimeX.Infrastructure/Persistence/Migrations/`
- [X] T018 [US1] Criar query, validator (`DashboardDto.period` em `data-model.md`) e handler em `src/UptimeX.Application/Dashboard/Queries/GetDashboard/` e registrar em `src/UptimeX.Application/DependencyInjection.cs`; listas vazias até a US3 (depende de T013–T016)
- [X] T019 [US1] Criar `src/UptimeX.Api/Controllers/DashboardController.cs` (`GET /api/v1/dashboard`) com Swagger e ProblemDetails
- [X] T020 [P] [US1] Criar `frontend/src/features/dashboard/api/dashboardApi.ts` e `hooks/useDashboard.ts` (chave `['dashboard', period]`)
- [X] T021 [P] [US1] Criar `frontend/src/components/ui/StatCard.tsx` e `StatCard.module.css` (ícone em círculo, rótulo, valor)
- [X] T022 [US1] Criar `frontend/src/features/dashboard/pages/DashboardPage.tsx` e `.module.css` com os cartões (total, online, offline, aguardando/pausados como detalhe, disponibilidade, tempo médio), seletor de período e estados (depende de T020, T021)
- [X] T023 [US1] Tornar o dashboard a página inicial: rota `/` em `frontend/src/app/router.tsx`, item "Dashboard" em `frontend/src/app/Sidebar.tsx` e destino padrão em `frontend/src/features/auth/pages/LoginPage.tsx`, `RegisterPage.tsx` e `frontend/src/features/auth/RequireAuth.tsx`; ajustar os testes afetados

**Checkpoint**: MVP utilizável sem tempo real.

## Phase 4: User Story 2 - Tempo real (P1)

**Goal**: o painel aberto se atualiza sozinho.

**Independent Test**: derrubar e recuperar um endpoint com o painel aberto; os valores mudam sem ação.

### Testes

- [X] T024 [P] [US2] Criar `RedisFixture` em `tests/UptimeX.Api.IntegrationTests/Infrastructure/RedisFixture.cs`
- [X] T025 [US2] Testes do hub (contrato `contracts/realtime.md`: recebe `dashboardChanged` após verificação, criar/editar/ativar/excluir endpoint e resolver incidente; rajada agrupada com o último aviso entregue; duas instâncias com Redis; falha do Redis não afeta verificação) em `tests/UptimeX.Api.IntegrationTests/Dashboard/DashboardRealtimeTests.cs`
- [X] T026 [P] [US2] Teste de higiene de logs (nenhum `access_token` nem URL de endpoint ao conectar no hub) em `tests/UptimeX.Api.IntegrationTests/Dashboard/DashboardLogHygieneTests.cs`
- [X] T027 [P] [US2] Testes do hook com cliente SignalR falso (invalida ao aviso e ao reconectar, sinaliza desatualizado, polling 15 s/60 s, desliga em DevAuth) em `frontend/src/features/dashboard/hooks/useDashboardLive.test.tsx`

### Implementação

- [X] T028 [US2] Criar `IDashboardNotifier.Changed(Guid tenantId)` (não bloqueia, não lança) em `src/UptimeX.Application/Abstractions/IDashboardNotifier.cs` e um dublê em `tests/UptimeX.Application.Tests/`
- [X] T029 [US2] Criar `DashboardHub` (`[Authorize]`, entra no grupo do claim `tenant_id`, sem métodos de cliente) em `src/UptimeX.Infrastructure/Realtime/DashboardHub.cs`
- [X] T030 [US2] Criar `SignalRDashboardNotifier` como hosted service com agrupamento de 2 s por organização (research R7) em `src/UptimeX.Infrastructure/Realtime/SignalRDashboardNotifier.cs`
- [X] T031 [US2] Adicionar `AddRealtime` (SignalR, backplane quando `Redis:ConnectionString` preenchido, aviso no startup se vazio fora de Development) em `src/UptimeX.Infrastructure/Realtime/RealtimeServiceCollectionExtensions.cs`, chamado em `Program.cs` (depende de T029, T030)
- [X] T032 [US2] Em `src/UptimeX.Api/Program.cs`: chamar `AddRealtime`, mapear `/hubs/dashboard` com `CloseOnAuthenticationExpiration`, e adicionar `MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)` (research R5)
- [X] T033 [US2] Aceitar `access_token` da query somente em `/hubs/*` (`OnMessageReceived`) em `src/UptimeX.Api/Security/JwtAuthenticationExtensions.cs`
- [X] T034 [US2] Chamar o notificador após `SaveChangesAsync` em `src/UptimeX.Application/Monitoring/Commands/RunCheck/RunCheckHandler.cs`
- [X] T035 [P] [US2] Chamar o notificador após gravar nos handlers `CreateEndpoint`, `UpdateEndpoint`, `SetEndpointStatus` e `DeleteEndpoint` em `src/UptimeX.Application/Endpoints/Commands/`
- [X] T036 [P] [US2] Chamar o notificador após gravar em `src/UptimeX.Application/Incidents/Commands/ResolveIncident/ResolveIncidentHandler.cs`
- [X] T037 [US2] Criar `frontend/src/features/dashboard/hooks/useDashboardLive.ts` (research R3, R4, R10): só WebSockets com `skipNegotiation`, token renovado antes de (re)conectar por `getFreshAuthToken` de `frontend/src/lib/http/client.ts`, usado como `accessTokenFactory`, reconexão sem limite (máx. 10 s), parar ao desmontar/logout
- [X] T038 [US2] Mostrar horário da última atualização e aviso de dados desatualizados em `frontend/src/features/dashboard/pages/DashboardPage.tsx`
- [X] T039 [P] [US2] Proxy WebSocket de `/hubs` em `frontend/vite.config.ts` (`ws: true`) e em `frontend/nginx.conf` (cabeçalhos `Upgrade`/`Connection`, timeout longo, `access_log off`)

**Checkpoint**: não publicar a US2 sem a US4.

## Phase 5: User Story 4 - Isolamento por organização (P1)

**Goal**: nenhum dado ou aviso cruza organizações; sessão encerrada para de receber.

**Independent Test**: duas organizações conectadas; eventos de A não chegam a B; logout encerra a conexão.

- [X] T040 [P] [US4] Testes REST e hub: duas organizações, sem sessão recusado, tentativa de escolher organização ignorada, em `tests/UptimeX.Api.IntegrationTests/Isolation/DashboardIsolationTests.cs`
- [X] T041 [P] [US4] Testes de logout, sessão revogada (redefinição de senha) e token expirado encerrando a conexão em até 5 s, em `tests/UptimeX.Api.IntegrationTests/Dashboard/DashboardSessionTests.cs`
- [X] T042 [US4] Criar `DashboardConnectionMonitor` (registro `connectionId → (userId, sessionId)`, verificação a cada 5 s com `ISessionRepository.IsActiveAsync` em escopo próprio, `Abort`) em `src/UptimeX.Infrastructure/Realtime/DashboardConnectionMonitor.cs`, ligado em `DashboardHub.cs` e registrado em `DependencyInjection.cs`

**Checkpoint**: US1, US2 e US4 prontas para publicar.

## Phase 6: User Story 3 - Incidentes ativos e últimas verificações (P2)

**Goal**: listas acionáveis no painel.

**Independent Test**: conteúdo, ordem, limites e links conferidos com vários endpoints.

### Testes

- [X] T043 [P] [US3] Integração: até 10 incidentes com contagem total, até 20 verificações em ordem, excluídos fora, pausado marcado, resolvido manualmente fora, em `tests/UptimeX.Api.IntegrationTests/Dashboard/DashboardListsTests.cs`
- [X] T044 [P] [US3] Testes das listas (conteúdo, links, "nenhum incidente em andamento") em `frontend/src/features/dashboard/components/DashboardLists.test.tsx`

### Implementação

- [X] T045 [US3] Adicionar consulta das 20 verificações mais recentes com nome do endpoint (`data-model.md` `DashboardDto.recentChecks`) em `src/UptimeX.Domain/Repositories/ICheckResultRepository.cs`, `src/UptimeX.Infrastructure/Persistence/Repositories/CheckResultRepository.cs` e dublês
- [X] T046 [US3] Preencher `activeIncidents`, `activeIncidentCount` (`data-model.md` `DashboardDto.activeIncidents`, `.activeIncidentCount`; usar `IIncidentRepository.ListAsync` e o mesmo cálculo de duração de `Incidents/Dtos/IncidentDtos.cs`) e `recentChecks` em `src/UptimeX.Application/Dashboard/Queries/GetDashboard/`
- [X] T047 [P] [US3] Criar `ActiveIncidents.tsx` em `frontend/src/features/dashboard/components/`, com links para `/endpoints/:id` e para a lista `/incidents`
- [X] T048 [P] [US3] Criar `RecentChecks.tsx` em `frontend/src/features/dashboard/components/`, com links para `/endpoints/:id`
- [X] T049 [US3] Compor o cartão "Incidentes ativos" e as duas colunas em `frontend/src/features/dashboard/pages/DashboardPage.tsx` e `.module.css`

## Phase 7: Visual das demais telas (FR-018, FR-019)

Só estilo; não alterar comportamento. Seguir `design.md`.

- [X] T050 Ajustar cartões, tabelas, cabeçalhos e paginação em `frontend/src/styles/page.module.css`
- [X] T051 [P] Ajustar os componentes em `frontend/src/components/ui/*.module.css`
- [X] T052 [P] Ajustar login, cadastro e recuperação de senha em `frontend/src/features/auth/pages/AuthPage.module.css`
- [X] T053 [P] Remover cores e raios fixos e revisar larguras de 360px em `frontend/src/features/endpoints/**/*.module.css` e `frontend/src/features/incidents/components/AvailabilityCard.module.css`

## Phase 8: Polish

- [X] T054 Teste de desempenho de SC-002 (100 endpoints, 1.000.000 de verificações, período 30d, < 2 s) em `tests/UptimeX.Api.IntegrationTests/Dashboard/DashboardPerformanceTests.cs`; se falhar, parar e revisar research R9
- [X] T055 [P] Documentar dashboard, `Redis__ConnectionString`, `/hubs` e o crédito MIT do Horizon UI em `README.md`
- [X] T056 Rodar `dotnet test UptimeX.sln`, `npm test` e `npm run build`, executar os cenários D1–D12 de `quickstart.md` e registrar os resultados nesse arquivo

## Dependencies & Execution Order

- Setup → Foundational → US1 → US2 → US4 → US3 → Visual → Polish.
- US2 depende da página e da rota da US1. US4 depende do hub da US2. US3 depende apenas da US1.
- T050–T053 dependem só da Phase 2 e podem ser feitas a qualquer momento depois dela.
- Arquivos compartilhados (sem paralelismo): `DashboardPage.tsx` (T022, T038, T049), `ICheckResultRepository.cs` (T016, T045), `Infrastructure/DependencyInjection.cs` (T031, T042).

## Parallel Examples

- **US1**: T010, T011, T012; depois T013, T014 e T020, T021.
- **US2**: T024, T026, T027; depois T035, T036, T039.
- **US4**: T040 e T041.
- **US3**: T043 e T044; depois T047 e T048.

## Implementation Strategy

1. **MVP**: Phases 1–3 (painel correto, sem tempo real). Validar.
2. Somar US2 + US4 e publicar juntas.
3. Somar US3, o visual das demais telas e o polimento.
