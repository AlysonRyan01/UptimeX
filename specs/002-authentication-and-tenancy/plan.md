# Implementation Plan: Autenticação e Gestão de Usuários/Organizações

**Branch**: `002-authentication-and-tenancy` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/002-authentication-and-tenancy/spec.md`

## Summary

Entregar identidade real no UptimeX: cadastro (que cria a organização), login, logout, JWT de acesso
de curta duração com refresh token opaco rotativo, recuperação de senha com link de uso único
enviado por WhatsApp (Evolution API) e proteção de todos os recursos existentes, com o tenant
sempre derivado da sessão. O backend adiciona Organization, User, Session, RefreshToken e
PasswordResetToken ao PostgreSQL, reaproveita o `ICurrentUser`/JWT Bearer já existentes da feature
001 e mantém o stub de Development isolado. O refresh token trafega em cookie `HttpOnly`
(`SameSite=Strict`, escopo `/api/v1/auth`) e o access token fica apenas em memória no navegador. O
access token carrega o id da sessão (`sid`), validado a cada requisição, o que torna logout,
reuso de refresh token e redefinição de senha efetivos imediatamente. O frontend ganha telas de
login, cadastro, recuperação e redefinição, rotas protegidas e renovação transparente. Monitoramento,
incidentes, notificações de disponibilidade e dashboard permanecem fora do escopo.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (LTS); TypeScript 5.x com Node.js 22 LTS (inalterado da 001)

**Primary Dependencies**: ASP.NET Core Web API (controllers), EF Core 10 + Npgsql, FluentValidation,
Serilog, JWT Bearer (já presentes); novos: `Microsoft.Extensions.Identity.Core` (somente
`PasswordHasher`, sem ASP.NET Identity completo) e `Microsoft.AspNetCore.RateLimiting` (embutido no
framework); `HttpClient` tipado para a Evolution API; frontend: React Router, TanStack Query, React
Hook Form, Zod, CSS Modules (já presentes), sem novas bibliotecas

**Storage**: PostgreSQL (fonte de verdade para usuários, organizações, sessões, refresh tokens e
tokens de redefinição). Redis, RabbitMQ, Quartz.NET e SignalR não são usados nesta entrega (ver
Constitution Check, Princípio IV)

**Testing**: xUnit para Domain/Application; xUnit + Testcontainers.PostgreSql + WebApplicationFactory
para integração com JWT real e notificador de WhatsApp falso; Vitest + React Testing Library + MSW
no frontend

**Target Platform**: Backend Linux em container Docker; SPA para navegadores modernos servida pelo
mesmo host/origem da API em produção (proxy `/api`), necessário para o cookie `SameSite=Strict`

**Project Type**: Aplicação web (SPA + Web API REST em camadas), extensão da feature 001

**Performance Goals**: login, cadastro e refresh com p95 < 500 ms (hash de senha ≈ 100 ms incluído);
validação de sessão por requisição adiciona uma consulta indexada por chave primária (< 5 ms);
resposta de recuperação de senha independente de existir a conta (envio assíncrono)

**Constraints**: tenant exclusivamente derivado do JWT; recurso de outro tenant → 404; credenciais
inválidas/bloqueio/conta inexistente → mesma resposta 401; respostas de recuperação idênticas; senhas,
refresh tokens, links de redefinição e API key da Evolution nunca em log; erros em ProblemDetails
(RFC 9457) com mensagens PT-BR; stub de Development falha o startup fora de Development; link de
redefinição trafega no fragmento da URL (`#token=`), que não chega a servidores nem logs de acesso

**Backend Result Pattern**: o `ErrorType` ganha `Unauthorized` (→ 401 ProblemDetails com `code`).
Falhas esperadas de auth (credenciais inválidas, refresh inválido, token de redefinição inválido →
validação por campo `token`) retornam `Result`/`Result<T>`; limite de frequência por IP é tratado
pelo middleware de rate limiting do framework (429 ProblemDetails + `Retry-After`), não por Result.
Exceções continuam reservadas a falhas inesperadas.

**Simplicity Constraints**: mesmos guardrails da 001 (seis projetos, sem MediatR/AutoMapper/
repositório genérico/Specification/eventos/pipelines/decorators/cache, handlers `sealed` injetados
no controller). Novas interfaces, todas fronteiras reais de infraestrutura ou repositórios
específicos: `IUserRepository`, `ISessionRepository`, `IPasswordResetRepository`, `IPasswordHasher`,
`IAccessTokenIssuer`, `IPasswordResetNotifier`. `ICurrentUser` ganha `SessionId`. Geração/hash de
tokens opacos é uma classe estática concreta (`OpaqueToken`) usando apenas a BCL.

**Scale/Scope**: MVP com um usuário por organização; 5 tabelas novas, 7 rotas REST em
`/api/v1/auth`, 4 telas novas + guarda de rotas + cabeçalho com usuário/sair

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Gate | Status | Evidence |
| --- | --- | --- |
| I. Arquitetura em Camadas e Isolamento de Domínio | PASS | `User`, `Organization`, `Session`, `RefreshToken`, `PasswordResetToken` e regras de ciclo de vida (rotação, bloqueio, expiração, consumo único) vivem em Domain; handlers em Application; hash, JWT, EF Core, HttpClient da Evolution e rate limiting ficam em Infrastructure/API atrás das interfaces acima; controllers só traduzem HTTP e cookies |
| II. Isolamento Multi-Tenant | PASS | `TenantId` = `OrganizationId` vindo somente do claim `tenant_id` do JWT; fallback para `sub` removido do `CurrentUser`; testes de integração com JWT real provam negação cruzada em todos os recursos da 001; JWT + refresh rotativo, logout invalida refresh, reset com token de uso único e expiração, senha com PBKDF2 + salt (exatamente o que o princípio exige) |
| III. Monitoramento Confiável e Preciso | N/A | Sem verificações nesta entrega |
| IV. Notificações Assíncronas e Observabilidade em Tempo Real | PASS com decisão registrada | O princípio trata de notificações de indisponibilidade/recuperação **de APIs monitoradas**, que continuam fora do escopo. A mensagem de redefinição de senha é transacional de autenticação: usa Evolution API (exigida), é enviada de forma assíncrona e não bloqueante por fila em processo (`Channel<T>` + `BackgroundService`) com retentativas, sem RabbitMQ; migrar para RabbitMQ quando houver notificações de monitoramento. Serilog com eventos de segurança e correlação, sem segredos |
| V. Qualidade, Testes e Entrega Contínua | PASS | xUnit + Testcontainers cobrindo autenticação, refresh/logout, isolamento e reset; FluentValidation; Swagger atualizado com contrato; CI existente roda tudo; segredos (`Jwt:Key`, `Evolution:ApiKey`) por variáveis de ambiente |
| VI. Result Pattern | PASS | Novo `ErrorType.Unauthorized`; mapeamento 401 documentado em `ResultHttpExtensions`; sem exceções para fluxo esperado. Recomenda-se emenda PATCH (1.2.1) à constituição para listar `Unauthorized` entre os erros esperados |
| VII. Simplicidade | PASS com justificativas | Ver Complexity Tracking para cada interface/dependência nova |
| Stack obrigatória | PASS | Evolution API usada; Redis/RabbitMQ/Quartz/SignalR não necessários; nada é substituído |

**Re-check pós-design (Phase 1)**: PASS — modelo de dados, contrato e quickstart mantêm as camadas,
o isolamento por `TenantId`, o Result pattern e os guardrails; nenhuma violação nova.

## Project Structure

### Documentation (this feature)

```text
specs/002-authentication-and-tenancy/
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

### Source Code (alterações sobre a estrutura da feature 001)

```text
src/
├── UptimeX.Domain/
│   ├── Entities/ Organization.cs, User.cs, Session.cs, RefreshToken.cs, PasswordResetToken.cs
│   ├── Repositories/ IUserRepository.cs, ISessionRepository.cs, IPasswordResetRepository.cs
│   └── Common/ ErrorType.cs (+Unauthorized), Error.cs (+Unauthorized factory)
├── UptimeX.Application/
│   ├── Abstractions/ ICurrentUser.cs (+SessionId), IPasswordHasher.cs, IAccessTokenIssuer.cs,
│   │                 IPasswordResetNotifier.cs
│   ├── Auth/
│   │   ├── OpaqueToken.cs, AuthOptions.cs
│   │   ├── Commands/ Register, Login, Refresh, Logout, ForgotPassword, ResetPassword
│   │   ├── Queries/ GetMe
│   │   └── Dtos/ AuthResultDto, UserDto
│   └── DependencyInjection.cs
├── UptimeX.Infrastructure/
│   ├── Persistence/ Configurations (5 novas), Repositories (3 novos), Migrations (nova)
│   ├── Security/ PasswordHasherAdapter.cs, JwtAccessTokenIssuer.cs
│   ├── Notifications/ EvolutionApiClient.cs, PasswordResetNotifier.cs (fila em processo +
│   │                  BackgroundService), DevelopmentPasswordResetNotifier.cs
│   └── DependencyInjection.cs
└── UptimeX.Api/
    ├── Controllers/ AuthController.cs
    ├── Contracts/Auth/ RegisterRequest, LoginRequest, ForgotPasswordRequest, ResetPasswordRequest
    ├── Security/ CurrentUser.cs (sem fallback), JwtAuthenticationExtensions.cs (validação de sessão),
    │             RefreshTokenCookie.cs
    ├── Extensions/ RateLimitingExtensions.cs, ResultHttpExtensions.cs (+401)
    └── Program.cs, appsettings*.json
tests/ (novos arquivos nos três projetos existentes)

frontend/src/
├── features/auth/
│   ├── api/authApi.ts
│   ├── AuthProvider.tsx, RequireAuth.tsx, useAuth.ts
│   ├── schemas/authSchemas.ts
│   └── pages/ LoginPage, RegisterPage, ForgotPasswordPage, ResetPasswordPage (+ testes)
├── lib/http/client.ts (token em memória, refresh single-flight e retry único em 401)
└── app/ router.tsx (rotas públicas e protegidas), App.tsx (usuário e botão sair)

docker-compose.yml (Evolution API em container, perfil `whatsapp`; variáveis Jwt/Frontend)
```

**Structure Decision**: extensão incremental da estrutura da 001, sem projetos novos. O fluxo de
auth vive em `Application/Auth` como pasta por caso de uso, no mesmo padrão de
`Endpoints`/`EndpointGroups`. Nenhuma FK liga `Endpoints`/`EndpointGroups` a `Organizations`: o
`TenantId` permanece um escopo opaco (decisão da 001), o que evita migrar dados de desenvolvimento
com tenants fictícios, que ficam órfãos e inacessíveis.

## Implementation Simplicity Guardrails

- Mesmos guardrails da 001 (seis projetos; proibidos MediatR, AutoMapper, repositório genérico,
  Specification, eventos de domínio, pipeline behaviors, decorators, cache).
- Nada de ASP.NET Identity completo (`UserManager`, `SignInManager`, tabelas AspNet*): usar apenas
  o `PasswordHasher`. Nada de biblioteca de rate limiting externa nem de Polly: o rate limiter é o
  do framework e as retentativas do envio são um laço simples de 3 tentativas.
- A fila de envio é um `Channel<T>` em processo com um `BackgroundService`; sem broker, sem outbox.
  Se o processo cair com mensagem pendente, o usuário solicita novamente (aceito no MVP).
- Frontend: Context do React somente para a sessão (token em memória + usuário); TanStack Query
  continua sendo o estado do servidor; sem Redux/Zustand.

## Complexity Tracking

| Adição | Problema concreto | Alternativa mais simples descartada |
| --- | --- | --- |
| `IPasswordHasher` | Isola o algoritmo de hash (fronteira de infraestrutura) para testes de Application sem custo de PBKDF2 | Chamar `PasswordHasher` direto no handler: acopla Application ao pacote e deixa testes lentos |
| `IAccessTokenIssuer` | Application precisa emitir JWT sem referenciar bibliotecas de token | Handler montando JWT: Application passaria a depender de `Microsoft.IdentityModel` |
| `IPasswordResetNotifier` | Fronteira real com a Evolution API (HTTP externo, falhas, retentativas) | Chamada HTTP inline no handler: bloquearia a resposta e criaria canal lateral de timing que revela se a conta existe |
| `ISessionRepository.IsActiveAsync` em cada requisição | Logout, reuso de refresh e redefinição de senha precisam invalidar o access token imediatamente (SC-005/FR-015) | Confiar só na expiração de 15 min: deixaria sessões encerradas válidas por até 15 minutos |
| Refresh token em cookie `HttpOnly` | Reduz exposição a XSS | `localStorage`: simples, mas qualquer XSS rouba a sessão de 7 dias. Custo aceito: exige mesma origem (proxy `/api`) e `SameSite=Strict` |
| `Unauthorized` em `ErrorType` | Falhas de autenticação esperadas precisam de 401 sem exceção | Lançar exceção: viola o Princípio VI |
