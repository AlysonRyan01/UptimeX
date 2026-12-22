# Data Model: Autenticação e Gestão de Usuários/Organizações

**Feature**: `002-authentication-and-tenancy` | **Date**: 2026-12-22

## Overview

Cinco tabelas novas no PostgreSQL. `Organization.Id` é o `TenantId` consumido por `Endpoints` e
`EndpointGroups` (feature 001, sem FK por decisão registrada no plano). O tenant nunca é aceito do
corpo, query ou cabeçalhos: vem do claim `tenant_id` do JWT. Todos os timestamps são `timestamptz`
em UTC via `TimeProvider`; todos os ids são UUIDv7 gerados na aplicação.

## Entities

### Organization (`organizations`)

| Campo | Tipo | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` | Sim | PK; é o `TenantId` |
| `Name` | `varchar(100)` | Sim | `Trim()`; 1–100; padrão = nome do usuário |
| `CreatedAtUtc` / `UpdatedAtUtc` | `timestamptz` | Sim | |

### User (`users`)

| Campo | Tipo | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` | Sim | PK |
| `OrganizationId` | `uuid` | Sim | FK → `organizations(Id)`; nesta entrega 1:1 na prática (sem unicidade imposta, para permitir evolução) |
| `Name` | `varchar(100)` | Sim | `Trim()`; 1–100 |
| `Email` | `varchar(254)` | Sim | `Trim()`, formato válido |
| `NormalizedEmail` | `varchar(254)` | Sim | `Email` em maiúsculas invariantes; **índice único global** |
| `WhatsAppNumber` | `varchar(15)` | Sim | Somente dígitos, 8–15, após remover espaços, `+`, `-`, `(`, `)`; **sem unicidade** |
| `PasswordHash` | `varchar(256)` | Sim | Saída do `PasswordHasher`; nunca exposta |
| `IsActive` | `boolean` | Sim | Padrão `true`; `false` nega todo acesso |
| `FailedLoginCount` | `integer` | Sim | Padrão 0; zera no login com sucesso |
| `LockoutEndUtc` | `timestamptz` | Não | Preenchido ao atingir o limite de falhas |
| `CreatedAtUtc` / `UpdatedAtUtc` | `timestamptz` | Sim | |

**Invariantes/operações (retornam `Result`, sem alterar estado em falha)**

- `User.Register(name, email, whatsApp, passwordHash, organizationId, now)` valida nome, e-mail e
  WhatsApp e normaliza; a política de senha é validada em Application (a entidade só recebe o hash).
- `RegisterFailedLogin(now, maxAttempts, lockout)` incrementa o contador e define `LockoutEndUtc`;
  `RegisterSuccessfulLogin()` zera contador e bloqueio; `IsLockedOut(now)`.
- `ChangePasswordHash(hash, now)`.

**Constraints**: `CHECK (char_length(trim(name)) BETWEEN 1 AND 100)`;
`CHECK (whatsapp_number ~ '^[0-9]{8,15}$')`; `UX_Users_NormalizedEmail (NormalizedEmail)`;
`IX_Users_OrganizationId`.

### Session (`sessions`)

Representa um login em um dispositivo (a "cadeia de renovação" da spec).

| Campo | Tipo | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` | Sim | PK; vai no claim `sid` |
| `UserId` | `uuid` | Sim | FK → `users(Id)` |
| `ExpiresAtUtc` | `timestamptz` | Sim | Fim da validade absoluta da sessão (emissão + 7 dias, acompanhando o último refresh) |
| `RevokedAtUtc` | `timestamptz` | Não | Preenchido por logout, reuso detectado ou redefinição de senha |
| `CreatedAtUtc` | `timestamptz` | Sim | |

**Estado**: `Ativa` (`RevokedAtUtc` nulo e `ExpiresAtUtc` futuro) → `Revogada`. Revogada é terminal.

**Constraint/índices**: `IX_Sessions_UserId` (revogação em massa).

### RefreshToken (`refresh_tokens`)

| Campo | Tipo | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` | Sim | PK |
| `SessionId` | `uuid` | Sim | FK → `sessions(Id)` |
| `TokenHash` | `char(64)` | Sim | SHA-256 hex do token; **único**; o token nunca é armazenado |
| `ExpiresAtUtc` | `timestamptz` | Sim | Emissão + 7 dias |
| `UsedAtUtc` | `timestamptz` | Não | Preenchido ao ser rotacionado |
| `CreatedAtUtc` | `timestamptz` | Sim | |

**Regras de `Refresh`** (domínio de `Session`/`RefreshToken`, devolvendo `Result`):

```text
token inexistente ........................ Unauthorized
sessão revogada ou expirada .............. Unauthorized
token expirado ........................... Unauthorized
token já usado há ≤ 10 s ................. Unauthorized (sem revogar; corrida legítima)
token já usado há > 10 s ................. revoga a sessão → Unauthorized
token ativo .............................. marca UsedAtUtc, cria novo token, renova ExpiresAtUtc da sessão
```

**Índices**: `UX_RefreshTokens_TokenHash`, `IX_RefreshTokens_SessionId`.

### PasswordResetToken (`password_reset_tokens`)

| Campo | Tipo | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` | Sim | PK |
| `UserId` | `uuid` | Sim | FK → `users(Id)` |
| `TokenHash` | `char(64)` | Sim | SHA-256 hex; **único** |
| `ExpiresAtUtc` | `timestamptz` | Sim | Emissão + 1 hora |
| `ConsumedAtUtc` | `timestamptz` | Não | Uso único |
| `InvalidatedAtUtc` | `timestamptz` | Não | Preenchido quando uma nova solicitação substitui o token |
| `CreatedAtUtc` | `timestamptz` | Sim | |

**Estado**: `Pendente` → `Consumido` | `Invalidado` | `Expirado` (derivado). Só `Pendente` e não
expirado é aceito.

**Índices**: `UX_PasswordResetTokens_TokenHash`, `IX_PasswordResetTokens_UserId`.

## Relationships

- Organization 1 ── N User (1:1 de fato nesta entrega).
- User 1 ── N Session 1 ── N RefreshToken.
- User 1 ── N PasswordResetToken.
- Organization.Id ↔ `Endpoints.TenantId`/`EndpointGroups.TenantId` (lógico, sem FK).

## Transações

- **Cadastro**: Organization + User na mesma unidade de trabalho; em seguida Session + RefreshToken
  (um único `SaveChangesAsync`). Falha de unicidade de e-mail → `Conflict("email_already_registered")`.
- **Refresh**: marcar token usado + criar novo + renovar sessão em um `SaveChangesAsync`. Concorrência
  entre duas renovações do mesmo token é resolvida por concorrência otimista em `RefreshToken`
  (`UsedAtUtc` com token de concorrência); quem perde recebe `Unauthorized`.
- **Redefinição**: consumir token + trocar hash + zerar bloqueio + revogar todas as sessões do
  usuário em um único `SaveChangesAsync`.
- **Solicitação de recuperação**: invalidar pendentes + criar novo em um `SaveChangesAsync`; o
  enfileiramento da mensagem ocorre após o commit.

## Error semantics (adições)

| Situação | Result | HTTP | `code` |
| --- | --- | --- | --- |
| Credenciais inválidas, conta bloqueada ou inexistente | `Unauthorized` | 401 | `invalid_credentials` |
| Refresh ausente/inválido/expirado/revogado/reuso | `Unauthorized` | 401 | `invalid_refresh_token` |
| Access token ausente, inválido, expirado ou sessão revogada | (pipeline JWT) | 401 | — |
| E-mail já cadastrado | `Conflict` | 409 | `email_already_registered` |
| Token de redefinição inválido/usado/expirado/invalidado | `Validation` (campo `token`) | 400 | `validation_error` |
| Dados inválidos (e-mail, WhatsApp, senha, nome) | `Validation` | 400 | `validation_error` |
| Excesso de requisições por IP | middleware | 429 | `rate_limited` + `Retry-After` |

## Requirement Traceability

| Requirement | Model / rule |
| --- | --- |
| FR-001–FR-004, FR-027 | `User` e `Organization`; normalização de e-mail e WhatsApp; política de senha em Application |
| FR-005 | `User.PasswordHash` via `IPasswordHasher` |
| FR-006–FR-007 | `FailedLoginCount`/`LockoutEndUtc`; rate limiter por IP |
| FR-008–FR-012 | `Session` + `RefreshToken`; regras de refresh; hash SHA-256 |
| FR-013–FR-015 | `PasswordResetToken`; revogação de sessões na redefinição |
| FR-016–FR-019 | Autorização global, `tenant_id` do JWT, `DevAuth` isolado |
| FR-020–FR-023 | Frontend (ver plano) |
| FR-024–FR-026 | `ResultHttpExtensions`, Serilog com eventos de segurança, OpenAPI |
