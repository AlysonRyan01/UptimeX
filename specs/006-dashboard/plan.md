# Implementation Plan: Dashboard da Organização em Tempo Real

**Branch**: `006-dashboard` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/006-dashboard/spec.md`

## Summary

Uma rota de leitura, `GET /api/v1/dashboard?period=24h|7d|30d`, calcula a visão geral a partir dos
dados das features 003 e 004. Um hub SignalR avisa os navegadores da organização de que **algo
mudou**, sem enviar dados; o frontend então refaz a consulta. Assim o isolamento e as regras de
cálculo ficam em um único lugar. Os handlers que alteram dados chamam `IDashboardNotifier` depois de
gravar; o adaptador agrupa rajadas e entrega pelo backplane Redis quando há várias instâncias. O
frontend ganha a página inicial de dashboard e o novo visual descrito em [design.md](./design.md).

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript 5.x, Node.js 22 (inalterado)

**Primary Dependencies**: existentes (ASP.NET Core, EF Core 10 + Npgsql, FluentValidation, Serilog,
Quartz; TanStack Query, React Router, CSS Modules). **Novas**: SignalR (do próprio ASP.NET Core),
`Microsoft.AspNetCore.SignalR.StackExchangeRedis`, `Testcontainers.Redis` (testes),
`Microsoft.AspNetCore.SignalR.Client` (testes) e `@microsoft/signalr` (frontend)

**Storage**: PostgreSQL, sem tabelas novas; um índice novo em `check_results`. Redis apenas como
backplane efêmero do SignalR

**Testing**: xUnit (Application); xUnit + Testcontainers (PostgreSQL, Redis) + WebApplicationFactory
(integração, isolamento, duas instâncias); Vitest + React Testing Library + MSW (frontend)

**Target Platform**: Backend em container Linux; SPA atrás de nginx; novo serviço `redis` no Compose

**Project Type**: Aplicação web (SPA + Web API em camadas)

**Performance Goals**: carga < 2 s com 100 endpoints e 1.000.000 de verificações (SC-002); mudança
visível em ≤ 5 s (SC-003); recuperação em ≤ 30 s após reconexão (SC-005)

**Constraints**: tudo filtrado por `TenantId` do token; mensagens em tempo real sem dados; falha do
tempo real nunca afeta verificações, incidentes ou notificações; token nunca em log

**Scale/Scope**: 1 rota REST, 1 hub, 1 página, redesenho do layout das telas existentes

## Constitution Check

| Princípio | Resultado | Como é atendido |
|-----------|-----------|-----------------|
| I. Camadas | PASS | `IDashboardNotifier` em Application; hub e adaptador SignalR/Redis em Infrastructure; controller só traduz HTTP |
| II. Multi-tenant | PASS | Consulta filtrada por `ICurrentUser.TenantId`; grupo do hub vem do claim, sem método chamável pelo cliente; testes de acesso cruzado em REST e hub |
| III. Monitoramento confiável | PASS | O aviso ocorre depois do commit, não bloqueia e engole falhas |
| IV. Tempo real | PASS | Cumpre o dashboard via SignalR com os seis indicadores; Serilog sem tokens |
| V. Qualidade e testes | PASS | Testcontainers com PostgreSQL e Redis reais; Swagger e contrato versionado |
| VI. Result pattern | PASS | Handler retorna `Result`; período inválido → 400 |
| VII. Simplicidade | PASS com justificativa | Sem projetos, eventos de domínio, decorators ou cache; ver Complexity Tracking |
| Stack obrigatória | PASS | SignalR e Redis (estado efêmero). Sem biblioteca de UI: visual em CSS Modules, ícones SVG locais |

**Gate**: aprovado antes da pesquisa e reavaliado após o desenho, sem violações.

## Project Structure

### Documentation (this feature)

```text
specs/006-dashboard/
├── spec.md  plan.md  research.md  data-model.md  quickstart.md  design.md
├── contracts/openapi.yaml
├── contracts/realtime.md
└── checklists/requirements.md
```

### Source Code

```text
src/UptimeX.Application/
├── Abstractions/IDashboardNotifier.cs
├── Dashboard/Dtos/DashboardDto.cs
├── Dashboard/Queries/GetDashboard/          # query, validator, handler
└── (handlers de verificação, endpoint e incidente passam a chamar o notificador)
src/UptimeX.Domain/Repositories/             # métodos de leitura novos nos repositórios existentes
src/UptimeX.Infrastructure/
├── Realtime/DashboardHub.cs, SignalRDashboardNotifier.cs, DashboardConnectionMonitor.cs
└── Persistence/                             # consultas e migração AddDashboardIndex
src/UptimeX.Api/
├── Controllers/DashboardController.cs
└── Program.cs                               # hub, token na query só em /hubs, nível de log
tests/…                                      # Application.Tests/Dashboard, Api.IntegrationTests/Dashboard
frontend/src/
├── app/AppShell, Sidebar, Topbar            # novo layout
├── components/ui/StatCard, Icons
├── features/dashboard/                      # api, hooks (useDashboard, useDashboardLive), página
├── styles/tokens.css, assets/fonts/         # visual Horizon
└── vite.config.ts, nginx.conf               # proxy WebSocket de /hubs
docker-compose.yml                           # + redis
```

**Structure Decision**: extensão da arquitetura existente, mantendo os seis projetos.

## Complexity Tracking

| Adição | Por que é necessária | Alternativa mais simples descartada |
|--------|----------------------|-------------------------------------|
| Redis como backplane + pacote | A instância que verifica pode não ser a que tem a conexão do usuário | SignalR só em memória: usado apenas quando `Redis:ConnectionString` está vazio (uma instância) |
| `IDashboardNotifier` | Fronteira com SignalR exigida pelo princípio I | Injetar `IHubContext` nos handlers: inverte a dependência |
| `@microsoft/signalr` | Cliente oficial do protocolo | Só polling: não cumpre o princípio IV |
| `DashboardConnectionMonitor` | Encerrar conexões de sessões revogadas (FR-014) | Esperar o token expirar: até 15 min recebendo avisos |
