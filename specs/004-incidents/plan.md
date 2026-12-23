# Implementation Plan: Incidentes de Indisponibilidade

**Branch**: `004-incidents` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/004-incidents/spec.md`

## Summary

Transformar as transições de estado já produzidas pelo monitoramento (feature 003) em incidentes
persistidos. Dentro da mesma transação em que o `RunCheckHandler` grava a verificação e atualiza
`endpoint_health`, a transição para Offline abre um incidente e a transição para Online o encerra
(consistência por construção, sem eventos nem job extra). O início do incidente é a primeira falha
da sequência, guardada em uma nova coluna `endpoint_health.failure_streak_started_at_utc`. No máximo
um incidente aberto por endpoint é garantido por índice único parcial; a corrida entre resolução
manual e recuperação automática é resolvida por token de concorrência na situação do incidente
(a mesma técnica dos refresh tokens da 002). Desativar um endpoint mantém o incidente aberto
("pausado" é derivado de `Endpoint.IsActive`); reativar encerra como "encerrado por reativação" e
excluir encerra como "encerrado por exclusão", nos handlers que já tratam essas operações. Os
períodos de pausa passam a ser registrados em uma tabela pequena (`endpoint_pauses`) porque a
disponibilidade precisa descontar o tempo pausado. A disponibilidade é calculada sob demanda por
uma consulta SQL de interseção de intervalos (sem tabela de agregados), por endpoint e para a
organização (média simples dos endpoints, conforme esclarecimento). A API ganha listagem filtrada
de incidentes (organização e endpoint), detalhe, resolução manual com descrição, edição da
descrição e disponibilidade; o frontend ganha a página de incidentes, o bloco de incidentes e
disponibilidade nos detalhes do endpoint e a ação de resolver, atualizando por polling.
Notificações e dashboard continuam fora do escopo.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (LTS); TypeScript 5.x com Node.js 22 LTS (inalterado)

**Primary Dependencies**: ASP.NET Core Web API (controllers), EF Core 10 + Npgsql (SQL bruto apenas
para a consulta de disponibilidade e o backfill da migração), FluentValidation, Serilog. Frontend:
TanStack Query, React Router, React Hook Form, Zod, CSS Modules (já presentes). **Nenhuma
dependência nova.** Nenhum job novo do Quartz: abrir e fechar incidentes acontece no fluxo de
verificação já existente

**Storage**: PostgreSQL (fonte de verdade): 2 tabelas novas, `incidents` e `endpoint_pauses`, e 1
coluna nova em `endpoint_health` (`failure_streak_started_at_utc`). Redis, RabbitMQ e SignalR não
são usados nesta entrega

**Testing**: xUnit para Domain/Application (repositórios em memória e relógio controlável); xUnit +
Testcontainers.PostgreSql + WebApplicationFactory para integração (reaproveita o
`MonitoringTestHost` da 003: servidor-alvo local, ciclo de despacho manual e relógio mutável);
Vitest + React Testing Library + MSW no frontend

**Target Platform**: Backend Linux em container Docker (uma ou mais instâncias da API); SPA servida
pelo mesmo host da API (proxy `/api`), como na 002 e na 003

**Project Type**: Aplicação web (SPA + Web API REST em camadas), extensão das features 001–003

**Performance Goals**: abertura/fechamento do incidente na mesma transação da verificação (≤ 10 s
da verificação, SC-001/SC-002); listas de incidentes e disponibilidade em < 1 s (p95) com 100.000
incidentes na organização (SC-005), via índices por `tenant_id`/`endpoint_id`/`started_at_utc` e
agregação em uma única consulta; resolver um incidente em < 1 s

**Constraints**: no máximo um incidente aberto por endpoint (índice único parcial), mesmo com mais
de uma instância; resolução manual e recuperação automática concorrentes resultam em um único
encerramento; tudo filtrado por `TenantId`; acesso cruzado → 404 idêntico ao inexistente; logs
sem URL, descrição, token ou segredo; horários em UTC; erros em ProblemDetails (RFC 9457) com
mensagens PT-BR; descrição como texto simples (React escapa; a API só limita tamanho)

**Backend Result Pattern**: falhas esperadas retornam `Result`/`Result<T>`: incidente inexistente
ou de outra organização → `NotFound`; filtros, período e descrição inválidos → `Validation` por
campo; resolver incidente já encerrado (inclusive por corrida) → `Conflict` com `code` estável
`incident_already_closed`. `ConcurrencyConflictException` (já existente, lançada pelo
`UnitOfWork`) é capturada nos handlers de resolução e convertida nesse `Conflict`; no fluxo de
verificação ela descarta a execução (ver R3). Sem exceções como controle de fluxo.

**Simplicity Constraints**: mesmos guardrails (seis projetos, sem MediatR/AutoMapper/repositório
genérico/Specification/eventos/pipelines/decorators/cache, handlers `sealed` injetados no
controller). Novas interfaces, todas repositórios específicos: `IIncidentRepository` e
`IEndpointPauseRepository`. Sem evento de domínio: o `RunCheckHandler`, o
`SetEndpointStatusHandler` e o `DeleteEndpointHandler` chamam os métodos da entidade `Incident`
diretamente, na mesma unidade de trabalho

**Scale/Scope**: 2 tabelas e 1 coluna novas, 7 rotas novas em `/api/v1` (5 em `/incidents`, mais
`/endpoints/{id}/incidents` e `/endpoints/{id}/availability`), 5 handlers novos, 4 handlers existentes
alterados (`RunCheck`, `SetEndpointStatus`, `DeleteEndpoint`, `CreateEndpoint`); frontend: 1
página, 4 componentes e 4 hooks novos, alterações na página de detalhes e na navegação

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Gate | Status | Evidence |
| --- | --- | --- |
| I. Arquitetura em Camadas e Isolamento de Domínio | PASS | `Incident` (ciclo de vida: abrir, resolver automática/manual, encerrar por reativação/exclusão, descrição) e `EndpointPause` vivem em Domain; handlers e DTOs em Application; mapeamento EF, índice parcial e SQL de disponibilidade em Infrastructure atrás de `IIncidentRepository`/`IEndpointPauseRepository`; controllers só traduzem HTTP |
| II. Isolamento Multi-Tenant | PASS | `TenantId` em `incidents` e `endpoint_pauses`; todo método de repositório recebe o `tenantId` do `ICurrentUser`; listar/detalhar/resolver/anotar/disponibilidade de outra organização → 404 (ou lista vazia nos filtros) idêntico ao inexistente; testes de acesso cruzado para cada rota nova |
| III. Monitoramento Confiável e Preciso | PASS | Incidentes abertos automaticamente na indisponibilidade, com início e recuperação, duração derivada e resolução manual com descrição — exatamente o que o princípio exige; a transição Offline continua sendo decidida pelo limite configurável da 003; a atomicidade com a verificação preserva "persistida exatamente uma vez" |
| IV. Notificações e Tempo Real | N/A nesta entrega | Notificação (RabbitMQ/WhatsApp) e dashboard (SignalR) pertencem às próximas features; o ponto onde o incidente abre/fecha (`RunCheckHandler`) é onde a feature de notificações enfileirará a mensagem. Serilog sem segredos continua valendo |
| V. Qualidade, Testes e Entrega Contínua | PASS | xUnit + Testcontainers; testes de ciclo de vida, concorrência, isolamento e cálculo de disponibilidade; FluentValidation nos filtros e na descrição; OpenAPI atualizado com teste de contrato; migração revisada com backfill; CI existente roda tudo |
| VI. Result Pattern | PASS | Ver "Backend Result Pattern" |
| VII. Simplicidade | PASS com justificativas | Ver Complexity Tracking |
| Stack obrigatória | PASS | PostgreSQL é a fonte de verdade; nada novo na stack |

**Re-check pós-design (Phase 1)**: PASS — modelo, contrato e quickstart mantêm camadas, isolamento
por `TenantId`, Result pattern e guardrails; nenhuma violação nova.

## Project Structure

### Documentation (this feature)

```text
specs/004-incidents/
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

### Source Code (alterações sobre a estrutura das features 001–003)

```text
src/
├── UptimeX.Domain/
│   ├── Entities/ Incident.cs, EndpointPause.cs
│   ├── Entities/EndpointHealth.cs (+ FailureStreakStartedAtUtc)
│   ├── Enums/ IncidentStatus.cs
│   └── Repositories/ IIncidentRepository.cs, IEndpointPauseRepository.cs
├── UptimeX.Application/
│   ├── Incidents/
│   │   ├── Commands/ ResolveIncident, UpdateIncidentDescription
│   │   ├── Queries/ ListIncidents (organização e endpoint), GetIncident, GetAvailability
│   │   └── Dtos/ IncidentDto, IncidentPageDto, AvailabilityDto
│   ├── Monitoring/Commands/RunCheck/RunCheckHandler.cs (abre/fecha incidente na transição)
│   ├── Endpoints/Commands/ SetEndpointStatus (pausa/reativação), DeleteEndpoint (exclusão),
│   │                       CreateEndpoint (endpoint criado inativo registra pausa)
│   └── DependencyInjection.cs
├── UptimeX.Infrastructure/
│   ├── Persistence/ Configurations (2 novas + EndpointHealth), Repositories (2 novos),
│   │                Migrations (nova, com backfill)
│   └── DependencyInjection.cs
└── UptimeX.Api/
    ├── Controllers/ IncidentsController.cs (novo), EndpointsController.cs (+ incidents, availability)
    ├── Contracts/Incidents/ ResolveIncidentRequest, UpdateIncidentDescriptionRequest
    └── Program.cs (sem mudanças de pipeline)
tests/ (novos arquivos nos três projetos existentes)

frontend/src/
├── features/incidents/
│   ├── api/ incidentsApi.ts
│   ├── hooks/ useIncidents.ts (lista, disponibilidade, resolver, descrição)
│   ├── components/ IncidentStatusBadge, IncidentList, ResolveIncidentModal, AvailabilityCard
│   ├── schemas/ incidentSchema.ts (Zod: descrição 1–1000)
│   └── pages/ IncidentListPage.tsx
├── features/endpoints/pages/EndpointDetailsPage.tsx (+ incidente em andamento, histórico, disponibilidade)
├── app/router.tsx (+ /incidents) e navegação (+ link "Incidentes")
└── test/handlers.ts (+ handlers MSW de incidentes)
```

**Structure Decision**: sem projetos novos. Incidentes ganham uma pasta própria em Domain
(entidades) e Application (`Incidents/`), seguindo o padrão `Monitoring/` da 003; o frontend ganha
uma feature `incidents/` separada de `endpoints/`, e a página de detalhes do endpoint apenas
compõe componentes dela.

## Complexity Tracking

| Item | Por que é necessário | Alternativa mais simples descartada |
| --- | --- | --- |
| Tabela `endpoint_pauses` | O tempo pausado precisa sair da disponibilidade (FR-012/FR-018) e o histórico de pausas não existe em lugar nenhum (`endpoints` só guarda `IsActive` e `UpdatedAtUtc`) | Derivar a pausa de `UpdatedAtUtc`: perde pausas anteriores e é sobrescrito por qualquer edição |
| Coluna `failure_streak_started_at_utc` | O início do incidente é a primeira falha da sequência (clarificação); sem a coluna seria preciso varrer `check_results` a cada abertura | Consultar o histórico: depende da retenção de 30 dias e de uma consulta extra por transição |
| SQL de disponibilidade por interseção de intervalos | A conta envolve interseção incidente × período × pausas por endpoint, com meta de < 1 s para 100.000 incidentes | Carregar incidentes na memória e somar em C#: não cabe na meta e move muitos dados |
| Token de concorrência em `Incident.Status` | Resolução manual e recuperação automática podem coincidir (FR-011) | Bloqueio explícito de linha: exigiria transação manual, fora do `IUnitOfWork` simples da constituição |
| Backfill na migração | Endpoints já Offline ou pausados na implantação precisam de incidente/pausa para satisfazer FR-007 e FR-018 desde o primeiro dia | Ignorar o legado: violaria a consistência exigida |
