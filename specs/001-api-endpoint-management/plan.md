# Implementation Plan: Cadastro e Gerenciamento de APIs

**Branch**: `001-api-endpoint-management` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/001-api-endpoint-management/spec.md`

**Note**: This template is filled in by the `/speckit.plan` command; its definition describes the execution workflow.

## Summary

Entregar o cadastro e gerenciamento completo de endpoints monitorados e grupos (projetos) no
UptimeX, com backend ASP.NET Core em camadas (Domain, Shared, Application, Infrastructure, API e
Tests),
persistência em PostgreSQL via EF Core e frontend React + TypeScript. A entrega inclui CRUD de
endpoints, ativação/desativação, validações de URL/método/intervalo/timeout/códigos HTTP, exclusão
lógica preservando histórico futuro, CRUD de grupos com contagem de endpoints, busca, filtros e
paginação, isolamento multi-tenant obrigatório no servidor, documentação Swagger/OpenAPI, testes
xUnit + Testcontainers e testes de frontend, além do baseline de Docker e GitHub Actions exigido
pela constituição. Todas as operações de Domain e Application retornam `Result`/`Result<T>` com
erros tipados, e os controllers traduzem esses resultados para ProblemDetails; exceções ficam
reservadas a falhas inesperadas. A execução periódica das verificações e demais funcionalidades de
monitoramento permanecem fora deste plano.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (LTS); TypeScript 5.x com Node.js 22 LTS

**Primary Dependencies**: ASP.NET Core Web API (controllers), EF Core 10 + Npgsql, FluentValidation,
Serilog, Swashbuckle.AspNetCore (Swagger/OpenAPI), JWT Bearer authentication; Result pattern próprio
(`Result`, `Result<T>`, `Error`, `ErrorType`) sem biblioteca externa; frontend com React, Vite,
React Router, TanStack Query, React Hook Form, Zod, CSS Modules; Vitest, React Testing Library e
MSW para testes de frontend

**Storage**: PostgreSQL (container Docker) como fonte de verdade. Redis, RabbitMQ, Quartz.NET,
SignalR e Evolution API não são utilizados nesta entrega porque não há monitoramento, notificações
ou tempo real neste escopo; nenhuma tecnologia obrigatória é substituída.

**Testing**: xUnit para domínio e aplicação; xUnit + Testcontainers.PostgreSql + WebApplicationFactory
para integração da API contra PostgreSQL real; Vitest + React Testing Library + MSW no frontend

**Target Platform**: Backend Linux em container Docker (desenvolvimento também em Windows/macOS);
frontend SPA para navegadores modernos com layout SaaS responsivo em desktop

**Project Type**: Aplicação web (SPA + Web API REST em camadas)

**Performance Goals**: Listagem/busca/filtro de endpoints com até 1.000 registros por tenant com
p95 inferior a 300 ms na API e visualização em menos de 5 segundos no navegador; operações de
criação/edição/exclusão com p95 inferior a 500 ms em ambiente local containerizado

**Constraints**: Isolamento multi-tenant em toda consulta e mutação no servidor; acesso cruzado
retorna 404 sem revelar existência; validações em PT-BR por campo; endpoint excluído é soft delete
e preserva histórico futuro; timeout não pode exceder o intervalo; mensagens de erro seguem
ProblemDetails (RFC 9457); sem cabeçalhos, corpo ou credenciais customizadas nas requisições
monitoradas; autenticação é fornecida por funcionalidade separada (JWT Bearer + claims de tenant)

**Backend Result Pattern**: `Result`, `Result<T>`, `Error` e `ErrorType` ficam em
`UptimeX.Domain/Common`; entidades e handlers de Application retornam `Result`/`Result<T>` para
erros esperados (validação, não encontrado, conflito) sem lançar exceções de controle de fluxo.
Falhas de FluentValidation são convertidas em `Error.Validation` com dicionário `errors` por campo.
Controllers traduzem o resultado via `ResultHttpExtensions` para ProblemDetails: validação → 400,
não encontrado/outro tenant → 404 genérico e conflito → 409 com `code`. Exceções são capturadas
apenas pelo middleware para falhas inesperadas, retornando 500 genérico com identificador de
correlação. O contrato HTTP externo em `contracts/openapi.yaml` não muda.

**Simplicity Constraints**: Manter o código mais simples possível e evitar abstrações desnecessárias:
sem MediatR, AutoMapper, repositório genérico, Specification pattern, eventos de domínio, pipelines
ou camadas extras. Seis projetos: Domain, Shared, Application, Infrastructure, API e Tests.
`UptimeX.Shared` é projeto folha sem dependências, apenas para primitivos transversais usados por
mais de uma camada (como `PagedResult<T>`), sem regras de negócio. Interfaces permitidas:
repositórios específicos, `IUnitOfWork` simples (apenas `SaveChangesAsync`) e `ICurrentUser`;
classes concretas e `sealed` por padrão. DTOs de Application
são reutilizados como respostas HTTP com mapeamento manual; no frontend, TanStack Query para estado
do servidor, React Hook Form + Zod para formulários e CSS Modules, sem estado global adicional ou
design system próprio.

**Scale/Scope**: Até 1.000 endpoints e dezenas de grupos por tenant no MVP; dois recursos REST
(endpoints e grupos), cinco rotas de interface (lista, cadastro, detalhes, edição de endpoint e
gestão de grupos) e um recorte vertical completo backend + frontend + testes + Docker + CI

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Gate | Status | Evidence |
| --- | --- | --- |
| I. Arquitetura em Camadas e Isolamento de Domínio | PASS | Projetos separados Domain, Shared, Application, Infrastructure, API e Tests; Shared é folha sem dependências e Domain referencia apenas Shared; dependências apontam para dentro; regras de domínio em entidades/validadores e handlers de Application retornam `Result`/`Result<T>`; controllers apenas traduzem HTTP e mapeiam resultados para ProblemDetails |
| II. Isolamento Multi-Tenant | PASS | Todo repositório e handler recebe o tenant resolvido de `ICurrentUser`; consultas filtram `TenantId`; recurso ausente ou de outro tenant retorna `Result` NotFound e 404 genérico; testes de integração provam a negação; JWT Bearer é o esquema de produção e o stub de desenvolvimento fica restrito ao ambiente Development |
| III. Monitoramento Confiável e Preciso | PASS | A entrega persiste todos os campos de configuração exigidos (URL, método, intervalo, timeout, códigos esperados, ativo e grupo) que o motor de verificações consumirá; execução de verificações está explicitamente fora de escopo nesta feature |
| IV. Notificações Assíncronas e Observabilidade em Tempo Real | PASS | Sem notificações ou SignalR neste recorte; Serilog é configurado desde o baseline, falhas inesperadas são logadas com correlação e nenhum token/segredo é registrado em log |
| V. Qualidade, Testes e Entrega Contínua | PASS | Testes de domínio/aplicação/API com xUnit + Testcontainers cobrem resultados de sucesso/falha sem exceções de fluxo esperado; FluentValidation nas fronteiras; Swagger/OpenAPI; Dockerfiles, docker compose e workflow GitHub Actions com build e testes de backend/frontend |
| Stack obrigatória | PASS | ASP.NET Core, C#, EF Core, PostgreSQL, FluentValidation, Serilog, xUnit + Testcontainers, Swagger/OpenAPI, Docker, GitHub Actions e React + TypeScript são usados; Redis/RabbitMQ/Quartz/SignalR/Evolution API não são necessários neste recorte e não são substituídos |

Nenhuma violação constitucional identificada antes da pesquisa.

**Re-check pós-design (Phase 1)**: PASS — o modelo de dados, o contrato OpenAPI e o quickstart
preservam a separação de camadas, o isolamento por `TenantId` em todas as operações, as validações
obrigatórias, o soft delete com preservação histórica, o Result pattern em Domain/Application sem
exceções para fluxos esperados, os guardrails de simplicidade e os gates de testes, documentação,
Docker e CI. O contrato HTTP externo permanece inalterado. Nenhuma nova violação foi introduzida.

## Project Structure

### Documentation (this feature)

```text
specs/001-api-endpoint-management/
├── plan.md              # This file (/speckit.plan command output)
├── research.md          # Phase 0 output (/speckit.plan command)
├── data-model.md        # Phase 1 output (/speckit.plan command)
├── quickstart.md        # Phase 1 output (/speckit.plan command)
├── contracts/
│   └── openapi.yaml     # REST API contract for endpoints and groups
├── checklists/
│   └── requirements.md  # Spec quality checklist
└── tasks.md             # Phase 2 output (/speckit.tasks command - NOT created by /speckit.plan)
```

### Source Code (repository root)

```text
UptimeX.sln
Directory.Build.props
src/
├── UptimeX.Domain/
│   ├── Entities/
│   │   ├── Endpoint.cs
│   │   └── EndpointGroup.cs
│   ├── Enums/
│   │   └── EndpointHttpMethod.cs
│   ├── Repositories/
│   │   ├── IEndpointRepository.cs
│   │   └── IEndpointGroupRepository.cs
│   └── Common/
│       ├── Error.cs
│       ├── ErrorType.cs
│       └── Result.cs
├── UptimeX.Shared/
│   └── PagedResult.cs
├── UptimeX.Application/
│   ├── Abstractions/
│   │   ├── ICurrentUser.cs
│   │   └── IUnitOfWork.cs
│   ├── Common/
│   │   └── ValidationResultExtensions.cs
│   ├── Endpoints/
│   │   ├── Commands/  # Create, Update, SetStatus, Delete
│   │   ├── Queries/   # GetById, List
│   │   └── Dtos/
│   ├── EndpointGroups/
│   │   ├── Commands/  # Create, Update, Delete
│   │   ├── Queries/   # List
│   │   └── Dtos/
│   └── DependencyInjection.cs
├── UptimeX.Infrastructure/
│   ├── Persistence/
│   │   ├── AppDbContext.cs
│   │   ├── Configurations/
│   │   ├── Repositories/
│   │   └── Migrations/
│   └── DependencyInjection.cs
└── UptimeX.Api/
    ├── Controllers/
    │   ├── EndpointsController.cs
    │   └── EndpointGroupsController.cs
    ├── Contracts/
    │   ├── Endpoints/
    │   └── Groups/
    ├── Security/
    │   ├── CurrentUser.cs
    │   ├── JwtAuthenticationExtensions.cs
    │   └── DevelopmentAuthenticationHandler.cs
    ├── Middleware/
    │   └── ExceptionHandlingMiddleware.cs
    ├── Extensions/
    │   └── ResultHttpExtensions.cs
    ├── Program.cs
    ├── appsettings.json
    ├── appsettings.Development.json
    └── Dockerfile
tests/
├── UptimeX.Domain.Tests/
├── UptimeX.Application.Tests/
└── UptimeX.Api.IntegrationTests/

frontend/
├── package.json
├── package-lock.json
├── vite.config.ts
├── tsconfig.json
├── Dockerfile
├── .env.development.example
├── src/
│   ├── app/
│   │   ├── App.tsx
│   │   ├── router.tsx
│   │   └── providers.tsx
│   ├── features/
│   │   ├── endpoints/
│   │   │   ├── api/
│   │   │   ├── components/
│   │   │   ├── hooks/
│   │   │   ├── pages/
│   │   │   └── schemas/
│   │   └── groups/
│   │       ├── api/
│   │       ├── components/
│   │       ├── hooks/
│   │       └── pages/
│   ├── components/ui/
│   ├── lib/http/
│   ├── styles/
│   └── test/
└── src/**/*.test.tsx

docker-compose.yml
.github/workflows/ci.yml
```

**Structure Decision**: monorepo com backend em camadas conforme a constituição na raiz (`src/` e
`tests/`, solução `UptimeX.sln` na raiz, com `src/UptimeX.Shared` como projeto folha referenciado
por Domain para tipos como `PagedResult<T>`) e frontend SPA separado em `frontend/`, reproduzindo a
divisão de stack do produto.
O baseline inclui Dockerfiles, `docker-compose.yml` para PostgreSQL local e workflow de CI para
build/testes das duas aplicações. A documentação da feature permanece em `specs/001-api-endpoint-management/`.
Os repositórios específicos consultam/rastreiam os agregados e o `IUnitOfWork` simples confirma a
unidade de trabalho via `SaveChangesAsync`; a exclusão de grupo carrega os endpoints do grupo,
desvincula-os pelo domínio, remove o grupo e salva tudo em uma única transação do EF Core.

## Implementation Simplicity Guardrails

> **Regra geral**: a solução mais simples que atende aos requisitos, à constituição e aos critérios
> de segurança vence. Toda nova abstração, dependência ou camada MUST resolver um problema concreto
> e ser justificada no PR; abstrações especulativas MUST ser removidas.

**Backend**

- Manter exatamente os seis projetos obrigatórios (Domain, Shared, Application, Infrastructure, API
  e Tests), sem projetos extras.
- `UptimeX.Shared` é projeto folha sem referências, restrito a primitivos transversais usados por
  mais de uma camada (como `PagedResult<T>`); sem regras de negócio, EF Core ou dependências de
  framework de entrega. Domain referencia apenas Shared; Application referencia Domain/Shared.
- PROIBIDO introduzir MediatR, AutoMapper, repositório genérico, Specification pattern, eventos de
  domínio, pipeline behaviors, decorators ou cache nesta entrega.
- Interfaces permitidas: `IEndpointRepository`, `IEndpointGroupRepository` (inversão exigida pela
  constituição), `IUnitOfWork` simples (apenas `SaveChangesAsync`, sem repositório genérico ou
  transações genéricas) e `ICurrentUser` (fronteira de autenticação). Handlers, validadores,
  serviços e entidades são classes concretas `sealed`, sem interface própria.
- Um handler concreto por caso de uso, injetado diretamente no controller; sem barramento ou
  despachante intermediário.
- Repositórios específicos consultam, adicionam e removem agregados rastreados; cada handler chama
  `IUnitOfWork.SaveChangesAsync` uma vez ao final. A exclusão de grupo carrega os endpoints do
  grupo, desvincula-os via domínio, remove o grupo e confirma tudo em uma única transação do EF
  Core.
- Controllers retornam DTOs de Application diretamente; a pasta `Contracts` contém apenas os
  modelos de entrada HTTP, mapeados manualmente para comandos/queries. Sem perfis ou mapeadores
  genéricos.
- Validações compartilhadas usam FluentValidation na Application e guardas de invariantes no
  Domain; não duplicar regras em helpers genéricos.

**Frontend**

- Usar TanStack Query para estado do servidor, React Hook Form + Zod para formulários e CSS Modules
  para estilo; não adicionar Redux, Zustand, biblioteca de UI ou design system nesta entrega.
- Componentes em `components/ui` somente quando reutilizados em dois ou mais lugares; sem
  formulários, tabelas ou modais genéricos configuráveis por metadados.
- Cliente HTTP tipado único em `lib/http`, sem camada extra de repositórios ou serviços no browser.

**Testes e revisão**

- Testes focam comportamento observável; integração de API usa PostgreSQL real via Testcontainers,
  sem mocks de repositório. Testes de Application usam fakes simples e diretos.
- Revisão de PR verifica os guardrails acima e rejeita complexidade sem justificativa explícita.

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

Nenhuma violação constitucional identificada; não há complexidade adicional a justificar.
