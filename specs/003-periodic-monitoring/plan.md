# Implementation Plan: Monitoramento Periódico de Endpoints

**Branch**: `003-periodic-monitoring` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/003-periodic-monitoring/spec.md`

## Summary

Fazer o UptimeX monitorar de fato: um despachante periódico (job do Quartz.NET a cada poucos
segundos) consulta no PostgreSQL quais endpoints ativos estão vencidos, reivindica cada um com uma
trava de curta duração (`FOR UPDATE SKIP LOCKED`, segura com várias instâncias) e entrega o
trabalho a uma fila em processo consumida por um número limitado de workers. Cada worker executa a
requisição HTTP (sem redirecionamentos, sem proxy, com timeout do endpoint e uma proteção contra
destinos internos aplicada na própria conexão), avalia o resultado contra os códigos esperados,
grava a verificação exatamente uma vez e atualiza o estado do endpoint (Online/Offline/Aguardando;
"Pausado" é derivado) numa única transação. O estado fica numa tabela própria
(`endpoint_health`) e as verificações numa tabela de histórico (`check_results`) com retenção de 30
dias apagada por outro job do Quartz. O vencimento é calculado a partir da última verificação
automática e do intervalo atual do endpoint, então mudanças de intervalo valem na hora, não há rajada
de reposição após uma parada e o agendamento é reconciliado sozinho após reinícios. A API ganha o
estado em `EndpointDto`, o filtro `state`, o histórico paginado com resumo e o pedido manual
("Verificar agora", 202 assíncrono). O frontend mostra o estado na lista e nos detalhes, o
histórico filtrável e o botão, atualizando por polling. Incidentes, notificações e dashboard
continuam fora do escopo.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (LTS); TypeScript 5.x com Node.js 22 LTS (inalterado)

**Primary Dependencies**: ASP.NET Core Web API (controllers), EF Core 10 + Npgsql (SQL bruto
apenas para a reivindicação `SKIP LOCKED`), FluentValidation, Serilog, rate limiting embutido
(já usado na 002); novo: `Quartz.Extensions.Hosting` 4.10.0 (`net10.0`), conforme a constituição;
`HttpClient` próprio do monitoramento com `SocketsHttpHandler` (BCL). Frontend: TanStack Query,
React Router, React Hook Form, Zod, CSS Modules (já presentes), sem novas bibliotecas

**Storage**: PostgreSQL (fonte de verdade): 2 tabelas novas, `endpoint_health` e `check_results`.
Quartz usa o `RAMJobStore` (jobs idempotentes e recriados no início; a fonte de verdade do
agendamento é o banco). Redis, RabbitMQ e SignalR não são usados nesta entrega (ver Constitution
Check)

**Testing**: xUnit para Domain/Application (probe falso e relógio controlável); xUnit +
Testcontainers.PostgreSql + WebApplicationFactory para integração, com destinos reais em um
servidor Kestrel local de teste (`Monitoring:AllowPrivateDestinations=true`) e testes separados que
provam o bloqueio com a proteção ligada; Vitest + React Testing Library + MSW no frontend

**Target Platform**: Backend Linux em container Docker (uma ou mais instâncias da API); SPA
servida pelo mesmo host da API (proxy `/api`), como na 002

**Project Type**: Aplicação web (SPA + Web API REST em camadas), extensão das features 001/002

**Performance Goals**: até 1.000 endpoints ativos com precisão de ±10 s (p95) sobre o intervalo;
histórico de 100.000 verificações por endpoint consultável em < 1 s (p95) via índice composto;
pedido manual aceito em < 1 s; consulta de vencidos em < 50 ms com 1.000 endpoints ativos

**Constraints**: nunca duas verificações simultâneas do mesmo endpoint, mesmo com mais de uma
instância; falha, lentidão ou erro de um endpoint não afeta os demais; destinos internos jamais
são conectados (validação no momento da conexão, não só no DNS); corpo e cabeçalhos do destino
nunca são armazenados nem logados; tudo filtrado por `TenantId`; erros em ProblemDetails (RFC
9457) com mensagens PT-BR; horários em UTC; o limite de falhas e a retenção são parâmetros de
plataforma, não campos do endpoint

**Backend Result Pattern**: falhas esperadas retornam `Result`/`Result<T>`: endpoint inexistente ou
de outro tenant → `NotFound` (404 genérico); filtros inválidos → `Validation` por campo; verificação
já em andamento e endpoint pausado → `Conflict` com `code` estável (`check_in_progress`,
`endpoint_paused`). O resultado de uma *verificação* (sucesso ou falha do destino) é dado de
domínio, nunca exceção. Exceções só para falhas inesperadas; dentro do worker um erro inesperado é
capturado e gravado como falha `InternalError` daquela verificação.

**Simplicity Constraints**: mesmos guardrails (seis projetos, sem MediatR/AutoMapper/repositório
genérico/Specification/eventos/pipelines/decorators/cache, handlers `sealed` injetados no
controller). Novas interfaces, todas fronteiras reais: `IEndpointProbe` (HTTP externo),
`IEndpointHealthRepository`, `ICheckResultRepository`, `ICheckQueue` (fila em processo). Nenhuma
abstração de agendador: os jobs do Quartz são classes finas em Infrastructure que chamam
`CheckDispatcher`/`RetentionPurger`.

**Scale/Scope**: 2 tabelas novas, 2 rotas novas e 2 alteradas em `/api/v1/endpoints`, 2 jobs do
Quartz, 1 pool de workers; frontend: badge de estado, filtro, cartão de saúde, histórico com filtros
e botão "Verificar agora"

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Gate | Status | Evidence |
| --- | --- | --- |
| I. Arquitetura em Camadas e Isolamento de Domínio | PASS | `CheckResult`, `EndpointHealth` (transições Online/Offline/Aguardando, contagem e limite), avaliação de sucesso por códigos esperados e categorias de falha vivem em Domain; `RunCheckHandler`, `RunManualCheckHandler`, consultas e despacho em Application; Quartz, `HttpClient`/`SocketsHttpHandler`, bloqueio de IPs, SQL de reivindicação e fila em processo ficam em Infrastructure atrás de `IEndpointProbe`, `IEndpointHealthRepository`, `ICheckResultRepository`, `ICheckQueue`; controllers só traduzem HTTP |
| II. Isolamento Multi-Tenant | PASS | `TenantId` em `endpoint_health` e `check_results`, todo repositório recebe `tenantId` do `ICurrentUser`; histórico/estado/pedido manual de outro tenant → 404 idêntico ao inexistente; testes de acesso cruzado para as 3 novas operações; o worker usa o `TenantId` do próprio endpoint, nunca de entrada externa |
| III. Monitoramento Confiável e Preciso | PASS (incidentes → feature seguinte) | Execução periódica automática por Quartz.NET; cada execução persistida exatamente uma vez com data/hora, código, tempo, resultado, mensagem e duração; offline só após o limite configurável de falhas consecutivas; falha individual não interrompe as demais; agendamento reconciliado no reinício (derivado do banco). **Abertura/fechamento de incidentes** é outra spec (004) e consumirá o estado e o histórico daqui |
| IV. Notificações e Tempo Real | N/A nesta entrega | Notificações, RabbitMQ e SignalR pertencem às features de notificações e dashboard; a interface atualiza por polling. Serilog com correlação e sem segredos continua valendo |
| V. Qualidade, Testes e Entrega Contínua | PASS | xUnit + Testcontainers; relógio controlável; FluentValidation nos filtros; Swagger/OpenAPI atualizado com contrato e teste de contrato; CI existente roda tudo; migração revisada; parâmetros por variáveis de ambiente |
| VI. Result Pattern | PASS | Ver "Backend Result Pattern"; sem exceções para fluxo esperado |
| VII. Simplicidade | PASS com justificativas | Ver Complexity Tracking |
| Stack obrigatória | PASS | Quartz.NET adotado (exigido); Redis não é necessário; PostgreSQL é a fonte de verdade |

**Re-check pós-design (Phase 1)**: PASS — modelo, contrato e quickstart mantêm as camadas, o
isolamento por `TenantId`, o Result pattern e os guardrails; nenhuma violação nova.

## Project Structure

### Documentation (this feature)

```text
specs/003-periodic-monitoring/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── openapi.yaml
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks (não criado aqui)
```

### Source Code (alterações sobre a estrutura das features 001 e 002)

```text
src/
├── UptimeX.Domain/
│   ├── Entities/ CheckResult.cs, EndpointHealth.cs
│   ├── Enums/ CheckOrigin.cs, CheckFailureCategory.cs, EndpointHealthState.cs
│   ├── Entities/Endpoint.cs (+ Endpoint.Evaluate(statusCode) → sucesso/falha)
│   └── Repositories/ IEndpointHealthRepository.cs, ICheckResultRepository.cs
├── UptimeX.Application/
│   ├── Abstractions/ IEndpointProbe.cs, ICheckQueue.cs
│   ├── Monitoring/
│   │   ├── MonitoringOptions.cs
│   │   ├── CheckDispatcher.cs (reivindica vencidos e enfileira)
│   │   ├── Commands/ RunCheck, RunManualCheck, PurgeOldChecks
│   │   ├── Queries/ ListChecks (histórico + resumo)
│   │   └── Dtos/ EndpointHealthDto, CheckResultDto, CheckHistoryDto, CheckSummaryDto
│   ├── Endpoints/ EndpointDto (+Health), ListEndpoints (+state), SetEndpointStatus (reset ao reativar)
│   └── DependencyInjection.cs
├── UptimeX.Infrastructure/
│   ├── Persistence/ Configurations (2 novas), Repositories (2 novos), Migrations (nova)
│   ├── Monitoring/
│   │   ├── HttpEndpointProbe.cs (HttpClient + SocketsHttpHandler.ConnectCallback)
│   │   ├── DestinationGuard.cs (classificação de IPs bloqueados)
│   │   ├── CheckWorkQueue.cs (Channel) + CheckWorkerService.cs (BackgroundService)
│   │   └── Jobs/ DispatchChecksJob.cs, PurgeChecksJob.cs
│   └── DependencyInjection.cs (Quartz, opções, HttpClient)
└── UptimeX.Api/
    ├── Controllers/ EndpointsController.cs (+GET/POST /{id}/checks, +state)
    ├── Contracts/Endpoints/ ListChecksRequest (query), mapeamento de erros
    ├── Extensions/ RateLimitingExtensions.cs (+ política `manual-check` por usuário)
    └── Program.cs, appsettings*.json (seção `Monitoring`)
tests/ (novos arquivos nos três projetos existentes)

frontend/src/features/endpoints/
├── api/ endpointsApi.ts (+health, state, checks)
├── components/ EndpointStatusBadge.tsx, EndpointHealthCard.tsx, CheckHistory.tsx, RunCheckButton.tsx
├── hooks/ useEndpointChecks.ts (+ polling)
└── pages/ EndpointListPage.tsx (badge e filtro), EndpointDetailsPage.tsx (cartão, histórico, botão)

docker-compose.yml (variáveis `Monitoring__*`)
```

**Structure Decision**: extensão incremental, sem projetos novos. O fluxo de monitoramento vive em
`Application/Monitoring` como pasta por caso de uso, no padrão de `Endpoints`/`Auth`. O estado do
endpoint fica em tabela própria (não em colunas de `endpoints`) para manter a feature 001 intocada
e permitir criar a linha de forma preguiçosa pelo despachante. `check_results` e `endpoint_health`
não têm FK para `endpoints` (tabelas de log/estado de escrita intensa; endpoints nunca são apagados
fisicamente, e o `TenantId` continua um escopo opaco, como na 001/002).

## Implementation Simplicity Guardrails

- Mesmos guardrails das features anteriores (seis projetos; proibidos MediatR, AutoMapper,
  repositório genérico, Specification, eventos de domínio, pipeline behaviors, decorators, cache).
- Sem um job do Quartz por endpoint e sem `AdoJobStore`: o agendamento é derivado do banco por um
  único despachante. Quartz entrega o relógio (job periódico) e a limpeza (job diário).
- Sem broker, outbox ou Redis: a fila de trabalho é um `Channel<T>` limitado em processo; se o
  processo cair, a trava de reivindicação expira e o endpoint é refeito (no máximo uma verificação
  perdida por endpoint).
- Sem biblioteca de resiliência (Polly) nem de DNS: a proteção é um `ConnectCallback` do
  `SocketsHttpHandler` com uma função pura de classificação de IPs.
- Frontend: sem Redux/Zustand e sem WebSocket; TanStack Query com `refetchInterval` para
  atualização periódica.

## Complexity Tracking

| Adição | Problema concreto | Alternativa mais simples descartada |
| --- | --- | --- |
| Quartz.NET (`Quartz.Extensions.Hosting`) | Exigido pela constituição (Princípio III) para o relógio do despachante e a limpeza | `BackgroundService` com `PeriodicTimer`: mais simples, mas contraria a stack obrigatória; mudar exigiria emenda |
| `IEndpointProbe` | Fronteira real de HTTP externo; permite testar a avaliação e o estado sem rede e isolar a proteção SSRF na infraestrutura | `HttpClient` direto no handler: acopla Application ao framework de rede e impede testes determinísticos |
| `IEndpointHealthRepository` com reivindicação `SKIP LOCKED` | Garantir uma única execução por endpoint com várias instâncias e sem rajada pós-parada | Lock em memória/`lock`: só vale com uma instância; Redis/lock distribuído: dependência extra desnecessária |
| `ICheckResultRepository` | Consulta paginada/filtrada e agregações do histórico, mais purge em lotes, com isolamento por tenant | Reutilizar `IEndpointRepository`: mistura responsabilidades e infla a interface da 001 |
| `ICheckQueue` | O pedido manual (Application) precisa entregar trabalho ao pool de workers (Infrastructure) | Executar a verificação inline na requisição HTTP: o usuário esperaria até 120 s e o pedido não seria assíncrono (spec FR-026) |
| Tabela `endpoint_health` separada | Mantém a 001 intocada e evita escrever em `endpoints` a cada verificação (contenção com edições do usuário) | Colunas de estado em `endpoints`: acopla monitoramento ao cadastro e disputa linhas com a edição |
| `ConnectCallback` com bloqueio de IPs | Proteção SSRF no endereço realmente conectado, imune a DNS rebinding (FR-018/FR-019) | Validar a URL no cadastro ou resolver DNS antes: vulnerável a rebinding e a nomes com múltiplos endereços |
| Política de rate limit `manual-check` por usuário | Impedir abuso do pedido manual (FR-027) | Sem limite: um usuário poderia gerar carga arbitrária contra destinos |
