# Implementation Plan: Notificações de Incidentes por WhatsApp

**Branch**: `005-notifications` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/005-notifications/spec.md`

## Summary

Avisar por WhatsApp os usuários da organização quando um incidente (feature 004) abre e quando é
resolvido (automática ou manualmente). Para não perder nem duplicar avisos, a decisão de avisar é
tomada **na mesma transação** que abre/fecha o incidente: um `NotificationPlanner` grava uma linha
`notifications` por destinatário elegível (preferências e endpoints silenciados já aplicados), com
índice único `(incident_id, user_id, kind)`. Essa tabela é a fonte de verdade (histórico, estado e
idempotência) e funciona como outbox. Um job Quartz curto publica as linhas pendentes no RabbitMQ
(exigido pela constituição, princípio IV) usando `FOR UPDATE SKIP LOCKED`, e um worker consome a
fila, monta o texto e envia pela Evolution API (já usada na 002). Falha temporária → nova tentativa
com espera crescente dentro de 15 minutos; depois, `Failed`. A resolução só é planejada para quem
teve a abertura `Sent`; reativação e exclusão do endpoint não geram aviso. A API ganha as
preferências do usuário (ligar/desligar e silenciar endpoints) e a consulta dos avisos de um
incidente; o frontend ganha a página de preferências, o botão de silenciar no endpoint e a lista de
avisos do incidente. Nenhum envio ocorre no caminho da verificação: falhas do broker ou do WhatsApp
nunca afetam verificações nem incidentes.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (LTS); TypeScript 5.x com Node.js 22 LTS (inalterado)

**Primary Dependencies**: ASP.NET Core Web API, EF Core 10 + Npgsql, FluentValidation, Serilog,
Quartz.NET (já presente), Evolution API (já presente, `EvolutionApiClient`). **Novas**:
`RabbitMQ.Client` (Infrastructure) e, nos testes, `Testcontainers.RabbitMq`. Frontend: TanStack
Query, React Router, React Hook Form, Zod, CSS Modules (sem dependência nova)

**Storage**: PostgreSQL (fonte de verdade): 3 tabelas novas — `notifications`,
`notification_preferences`, `notification_muted_endpoints`. RabbitMQ apenas como transporte (uma fila
durável `uptimex.notifications` com mensagem `{ notificationId }`); Redis e SignalR não são usados

**Testing**: xUnit para Domain/Application (repositórios e remetente de WhatsApp em memória, relógio
controlável); xUnit + Testcontainers (PostgreSQL e **RabbitMQ reais**) + WebApplicationFactory para
integração, reaproveitando o `MonitoringTestHost`, com um remetente de WhatsApp falso configurável
(sucesso, falha temporária, rejeição); Vitest + React Testing Library + MSW no frontend

**Target Platform**: Backend Linux em container Docker (uma ou mais instâncias da API); novo serviço
`rabbitmq` no `docker-compose.yml`; SPA servida como nas features anteriores

**Project Type**: Aplicação web (SPA + Web API REST em camadas), extensão das features 001–004

**Performance Goals**: aviso de abertura entregue ao WhatsApp em ≤ 60 s para 95% dos casos (SC-001);
1.000 destinatários processados em ≤ 5 min (SC-008); consulta de avisos de um incidente < 1 s;
ciclo de verificação sem degradação > 5% com o WhatsApp fora do ar (SC-003)

**Constraints**: nenhuma chamada de rede dentro da transação de verificação (apenas linhas no
banco); no máximo uma linha por `(incidente, usuário, tipo)`; funciona com várias instâncias
(`SKIP LOCKED` + estado condicionado por token de concorrência); janela de tentativas de 15 minutos;
tudo filtrado por `TenantId`; acesso cruzado → 404 idêntico ao inexistente; logs e registros sem
número completo, URL, token ou texto da descrição; mensagens em texto simples em PT-BR

**Scale/Scope**: 5 histórias; 2 migrações de tabela no mesmo `AddNotifications`; 4 rotas novas;
1 página e 2 componentes no frontend; 1 serviço novo no Docker Compose

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Resultado | Como é atendido |
|-----------|-----------|-----------------|
| I. Camadas e isolamento de domínio | PASS | Entidades e regras de elegibilidade em Domain/Application; EF Core, RabbitMQ e Evolution em Infrastructure atrás de `INotificationRepository`, `INotificationQueue` e `IWhatsAppSender` (fronteiras reais de infraestrutura). Controllers só traduzem HTTP |
| II. Isolamento multi-tenant | PASS | Toda consulta/mutação filtra por `TenantId`; preferências só do próprio usuário; silenciar endpoint de outra organização → 404; avisos de incidente alheio → 404 idêntico ao inexistente; testes de acesso cruzado para cada rota |
| III. Monitoramento confiável | PASS | Linhas de aviso são gravadas na mesma transação do incidente (sem evento, sem perda); nenhum envio no caminho da verificação; publicador é job Quartz que sobrevive a reinício |
| IV. Notificações assíncronas | PASS | **Cumpre a exigência de RabbitMQ** (pendência registrada nos planos 002/004): fila durável, worker consumidor, Evolution API em container, preferências e histórico persistidos por usuário, retentativas idempotentes (índice único + estado), falhas sem bloquear verificações. SignalR/dashboard continuam fora do escopo. Serilog sem segredos |
| V. Qualidade e testes | PASS | Testes de despacho com RabbitMQ real (Testcontainers), tolerância a falhas, reinício e duas instâncias; FluentValidation nas fronteiras; Swagger/OpenAPI e contrato versionado |
| VI. Result pattern | PASS | Handlers retornam `Result`; 404/400 como ProblemDetails; exceções só para falhas inesperadas (o consumidor captura e converte falhas de envio em estado) |
| VII. Simplicidade | PASS com justificativa | Sem MediatR/eventos de domínio/decorators; `NotificationPlanner` é classe concreta sealed compartilhada por dois handlers; interfaces apenas nas fronteiras reais (repositório, fila, WhatsApp). A fila RabbitMQ é exigida pela constituição; atrasos e retentativas ficam no banco (`next_attempt_at_utc`) em vez de exchanges de atraso/DLX |
| Stack obrigatória | PASS | RabbitMQ e Evolution API adotados; Redis não é necessário; PostgreSQL é a fonte de verdade |

**Gate**: aprovado, sem violações; ver "Complexity Tracking" para as adições justificadas.

## Project Structure

### Documentation (this feature)

```text
specs/005-notifications/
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

### Source Code (repository root)

```text
src/
├── UptimeX.Domain/
│   ├── Entities/Notification.cs                   # novo: tipo, estado, tentativas, transições
│   ├── Entities/NotificationPreference.cs         # novo: liga/desliga + endpoints silenciados
│   ├── Enums/NotificationKind.cs, NotificationStatus.cs
│   └── Repositories/INotificationRepository.cs, INotificationPreferenceRepository.cs
├── UptimeX.Application/
│   ├── Abstractions/INotificationQueue.cs, IWhatsAppSender.cs   # fronteiras de infraestrutura
│   ├── Notifications/
│   │   ├── NotificationPlanner.cs                 # decide destinatários na transação do incidente
│   │   ├── NotificationDelivery.cs                # processa uma notificação (consumidor)
│   │   ├── NotificationPublisher.cs               # publica pendentes (chamado pelo job)
│   │   ├── MessageBuilder.cs                      # texto simples em PT-BR, truncado
│   │   ├── Dtos/NotificationDtos.cs
│   │   ├── Commands/UpdatePreferences/, SetEndpointMuted/
│   │   └── Queries/GetPreferences/, ListIncidentNotifications/
│   ├── Monitoring/Commands/RunCheck/RunCheckHandler.cs     # chama o planner (abre/fecha)
│   └── Incidents/Commands/ResolveIncident/ResolveIncidentHandler.cs  # chama o planner
├── UptimeX.Infrastructure/
│   ├── Notifications/RabbitMqNotificationQueue.cs, RabbitMqOptions.cs,
│   │                 NotificationConsumerService.cs, EvolutionWhatsAppSender.cs
│   ├── Monitoring/Jobs/PublishNotificationsJob.cs          # Quartz, a cada ~2 s
│   └── Persistence/                               # configs, repositórios, migração AddNotifications
└── UptimeX.Api/
    ├── Controllers/NotificationsController.cs     # preferências
    ├── Controllers/IncidentsController.cs         # GET /incidents/{id}/notifications
    └── Contracts/Notifications/                   # corpos de entrada

tests/
├── UptimeX.Domain.Tests/Entities/NotificationDomainTests.cs
├── UptimeX.Application.Tests/Notifications/       # planner, entrega, preferências, consulta
└── UptimeX.Api.IntegrationTests/Notifications/    # fluxo ponta a ponta com RabbitMQ real, isolamento

frontend/src/features/notifications/               # api, hooks, schemas, página e componentes
docker-compose.yml                                 # + serviço rabbitmq (perfil full)
```

**Structure Decision**: extensão da arquitetura em camadas existente, sem projetos novos (seis
projetos mantidos). O transporte RabbitMQ fica isolado em Infrastructure; Application conhece
apenas `INotificationQueue` e `IWhatsAppSender`. O frontend ganha a feature `notifications`.

## Complexity Tracking

| Adição | Por que é necessária | Alternativa mais simples descartada |
|--------|----------------------|-------------------------------------|
| RabbitMQ + `RabbitMQ.Client` + serviço no Compose | Exigência explícita da constituição (IV) e promessa registrada nos planos 002 e 004 | Fila em processo (`Channel<T>`) como na 002: perde mensagens no reinício e não coordena instâncias |
| Tabela `notifications` como outbox | Garante que o aviso é decidido atomicamente com o incidente, deduplica por índice único e serve de histórico (FR-013) | Publicar direto no broker dentro do handler: dual write, pode perder ou duplicar e acopla a verificação ao broker |
| Job Quartz de publicação | Esvazia o outbox de forma periódica e resiliente a reinícios (princípio III) | Publicar no `SaveChanges`: mesma falha de dual write |
| `NotificationPlanner` | Duas origens (verificação e resolução manual) compartilham a regra de destinatários | Duplicar a regra em dois handlers |
