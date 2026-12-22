# Data Model: Cadastro e Gerenciamento de APIs

**Feature**: `001-api-endpoint-management` | **Date**: 2026-12-22

## Overview

O modelo possui duas entidades persistidas no PostgreSQL — **Endpoint** e **EndpointGroup** — ambas
isoladas por um `TenantId` opaco (usuário ou organização autenticada). O escopo do tenant é
resolvido pelo backend a partir do principal autenticado e nunca é aceito do corpo ou da query da
requisição. Usuários e organizações não são persistidos nesta feature.

## Entities

### Endpoint

Representa uma API configurada para monitoramento futuro.

| Campo | Tipo (PostgreSQL) | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` (UUIDv7) | Sim | Chave primária gerada na aplicação |
| `TenantId` | `uuid` | Sim | Escopo de propriedade; indexado em todas as consultas |
| `GroupId` | `uuid` | Não | Chave estrangeira composta com `TenantId` para `EndpointGroup`; nulo = sem grupo |
| `Name` | `varchar(100)` | Sim | Normalizado com `Trim()`; 1–100 caracteres |
| `Url` | `varchar(2048)` | Sim | URI absoluta `http` ou `https`; até 2048 caracteres |
| `HttpMethod` | `varchar(10)` | Sim | Um de `GET`, `POST`, `PUT`, `PATCH`, `DELETE`, `HEAD`, `OPTIONS` |
| `IntervalSeconds` | `integer` | Sim | Inteiro entre 30 e 86.400; padrão 300 |
| `TimeoutSeconds` | `integer` | Sim | Inteiro entre 1 e 120; padrão 30; MUST ser ≤ `IntervalSeconds` |
| `ExpectedStatusCodes` | `integer[]` | Sim | Lista ordenada e sem duplicatas; 1 a 500 itens; cada código entre 100 e 599; padrão `{200}` |
| `IsActive` | `boolean` | Sim | Padrão `true`; controla elegibilidade para monitoramento |
| `IsDeleted` | `boolean` | Sim | Padrão `false`; exclusão lógica |
| `DeletedAtUtc` | `timestamptz` | Não | Preenchido exatamente quando `IsDeleted = true` |
| `CreatedAtUtc` | `timestamptz` | Sim | Definido no cadastro via `TimeProvider` (UTC) |
| `UpdatedAtUtc` | `timestamptz` | Sim | Atualizado em toda mutação (UTC) |

**Invariantes de domínio**

- `Name`, `Url`, `HttpMethod`, `IntervalSeconds`, `TimeoutSeconds` e `ExpectedStatusCodes` são
  validados na criação e em toda atualização (FR-002 a FR-007).
- `TimeoutSeconds <= IntervalSeconds` em qualquer estado (FR-006).
- `ExpectedStatusCodes` é normalizado para ordem ascendente e sem duplicatas antes de persistir.
- `Url` não precisa ser única; nomes também não (FR e edge cases permitem duplicidade de URL).
- `IsDeleted` e `DeletedAtUtc` são alterados somente por `SoftDelete()`; um endpoint removido não
  aceita novas mutações.
- `GroupId`, quando informado, deve referenciar um grupo do mesmo `TenantId` (FR-018, FR-021).

**Transições de estado**

```text
[Novo] --Create--> [Ativo, IsDeleted=false]
[Ativo] --SetActive(false)--> [Inativo, IsDeleted=false]
[Inativo] --SetActive(true)--> [Ativo, IsDeleted=false]
[Ativo|Inativo] --Update(...)--> [Ativo|Inativo, IsDeleted=false]
[Ativo|Inativo] --Delete()--> [IsDeleted=true, DeletedAtUtc=agora]
[IsDeleted=true] --nenhuma--> [terminal nesta feature]
```

`Update` preserva `IsActive`, `TenantId`, `CreatedAtUtc` e não reativa registros removidos.

**Result pattern nas operações de domínio**

- `Endpoint.Create(...)` retorna `Result<Endpoint>`; `Endpoint.Update(...)`,
  `Endpoint.SetActive(bool)` e `Endpoint.SoftDelete()` retornam `Result`; `EndpointGroup.Create(...)`
  retorna `Result<EndpointGroup>` e `EndpointGroup.Update(...)` retorna `Result`.
- Uma operação que falha retorna `Result.Failure(Error)` com `ErrorType.Validation`, `NotFound` ou
  `Conflict` e não altera campos, timestamps ou vínculos da entidade.
- Regras de validação compartilhadas com FluentValidation usam os mesmos limites; mensagens de
  apresentação em PT-BR são produzidas pelo validador e os erros de domínio são convertidos em
  `Error.Validation` com mapa por campo antes de chegar ao controller.

**Índices e constraints**

- `PK_Endpoints (Id)`.
- `FK_Endpoints_EndpointGroups (GroupId, TenantId)` → `EndpointGroups (Id, TenantId)`,
  `ON DELETE RESTRICT` (o handler de exclusão de grupo desvincula os endpoints pelo domínio e salva
  a remoção na mesma unidade de trabalho via `IUnitOfWork.SaveChangesAsync`).
- `CHECK (char_length(trim(Name)) BETWEEN 1 AND 100)`.
- `CHECK (http_method IN ('GET','POST','PUT','PATCH','DELETE','HEAD','OPTIONS'))`.
- `CHECK (interval_seconds BETWEEN 30 AND 86400)`.
- `CHECK (timeout_seconds BETWEEN 1 AND 120 AND timeout_seconds <= interval_seconds)`.
- `CHECK (cardinality(expected_status_codes) BETWEEN 1 AND 500)`.
- `CHECK (is_deleted = (deleted_at_utc IS NOT NULL))`.
- `IX_Endpoints_Tenant_Deleted_Name (TenantId, IsDeleted, Name)` para listagem ordenada.
- `IX_Endpoints_Tenant_Group_Deleted (TenantId, GroupId, IsDeleted)` para filtro por grupo.
- `IX_Endpoints_Tenant_Active_Deleted (TenantId, IsActive, IsDeleted)` para filtro por estado.

### EndpointGroup

Representa um grupo/projeto lógico de endpoints pertencente a um tenant.

| Campo | Tipo (PostgreSQL) | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` (UUIDv7) | Sim | Chave primária gerada na aplicação |
| `TenantId` | `uuid` | Sim | Escopo de propriedade |
| `Name` | `varchar(80)` | Sim | Normalizado com `Trim()`; 1–80 caracteres |
| `NormalizedName` | `varchar(80)` | Sim | `Name` em maiúsculas invariantes; unicidade por tenant |
| `Description` | `varchar(255)` | Não | Opcional; até 255 caracteres após `Trim()`; vazio vira `null` |
| `CreatedAtUtc` | `timestamptz` | Sim | Definido via `TimeProvider` (UTC) |
| `UpdatedAtUtc` | `timestamptz` | Sim | Atualizado em toda mutação (UTC) |

**Invariantes de domínio**

- `Name` obrigatório com 1–80 caracteres (FR-016).
- `NormalizedName` é calculado a partir de `Name` e é único dentro do `TenantId` (FR-017).
- `Description` normalizada (`Trim()`); texto vazio é armazenado como `null`.
- Grupo não possui exclusão lógica: ao ser excluído, é removido fisicamente e os endpoints que o
  referenciavam passam a ter `GroupId = null` na mesma unidade de trabalho confirmada por
  `IUnitOfWork.SaveChangesAsync` (FR-019).

**Índices e constraints**

- `PK_EndpointGroups (Id)`.
- `AK_EndpointGroups_Id_Tenant (Id, TenantId)` para suportar a FK composta de `Endpoints`.
- `UX_EndpointGroups_Tenant_NormalizedName (TenantId, NormalizedName)` único (FR-017).
- `CHECK (char_length(trim(Name)) BETWEEN 1 AND 80)`.
- `CHECK (description IS NULL OR char_length(description) <= 255)`.
- `IX_EndpointGroups_Tenant_Name (TenantId, Name)` para listagem ordenada.

## Relationships

- **Tenant (externo) 1 ── N EndpointGroup**: todo grupo pertence a exatamente um tenant.
- **Tenant (externo) 1 ── N Endpoint**: todo endpoint pertence a exatamente um tenant.
- **EndpointGroup 0..1 ── N Endpoint**: um endpoint pertence a no máximo um grupo; um grupo contém
  zero ou mais endpoints. A FK composta `(GroupId, TenantId)` garante que o grupo e o endpoint
  compartilham o mesmo tenant.
- A contagem `endpointCount` de um grupo considera apenas endpoints com `IsDeleted = false`.
- Excluir um grupo: o handler carrega os endpoints do grupo, desvincula cada um via domínio e
  remove o grupo; `IUnitOfWork.SaveChangesAsync` confirma o `UPDATE` de desvinculação e o `DELETE`
  do grupo na mesma transação.
- Excluir um endpoint: apenas `IsDeleted = true` e `DeletedAtUtc = agora`; permanece referenciável
  por históricos futuros.

## Tenant Isolation Rules

1. `TenantId` é obtido exclusivamente de `ICurrentUser` no servidor; payloads e query strings não
   podem defini-lo.
2. Toda assinatura de repositório exige `tenantId` como parâmetro; não existe consulta sem escopo.
3. Consultas de endpoint incluem `TenantId == tenantId && !IsDeleted`.
4. Consultas de grupo incluem `TenantId == tenantId`.
5. Ao atribuir `GroupId`, o handler busca o grupo com `tenantId`; grupo inexistente ou de outro
   tenant resulta no mesmo erro de validação genérico, sem revelar existência.
6. Buscar, editar, alternar estado ou excluir endpoint/grupo de outro tenant retorna 404.
7. O nome normalizado de grupo é único apenas dentro do tenant; tenants diferentes podem reutilizar
   o mesmo nome.
8. Testes de integração MUST cobrir todos os recursos (endpoint e grupo) e todas as operações
   (listar, consultar, criar vínculo, editar, ativar/desativar, excluir) com dois tenants distintos.

## Result Pattern and Error Semantics

Todos os casos de uso de Domain e Application retornam `Result`/`Result<T>` para resultados
esperados. `Error` contém `Code`, `Message`, `Type` (`ErrorType`) e, para validação, o dicionário
`Errors` por campo. A camada API não lança nem captura exceções para esses casos: converte o
resultado em ProblemDetails (RFC 9457) sem alterar o contrato externo.

| Situação | Result | HTTP | Corpo |
| --- | --- | --- | --- |
| Payload/query inválido (URL, método, intervalo, timeout, códigos, nome, grupo) | `Failure(Error.Validation)` | 400 | ProblemDetails com `errors` por campo em PT-BR |
| Recurso inexistente ou pertencente a outro tenant | `Failure(Error.NotFound)` | 404 | ProblemDetails genérico, sem revelar existência |
| Nome de grupo duplicado no tenant | `Failure(Error.Conflict("group_name_conflict"))` | 409 | ProblemDetails com `code: group_name_conflict` |
| Operação concluída | `Success(value)` | 200/201/204 conforme contrato | Valor/DTO ou vazio |
| Exceção inesperada (banco, rede, bug) | não convertida em Result de negócio | 500 | ProblemDetails genérico com `traceId`; log estruturado via Serilog |

Validações FluentValidation são executadas no início dos handlers e convertidas em
`Error.Validation` por `ValidationResultExtensions`; nenhuma escrita é executada quando o resultado
é falha (FR-023). A busca por recurso de outro tenant retorna o mesmo `Error.NotFound` de um ID
inexistente (FR-022), e os testes de Domain/Application afirmam `IsFailure`/`Error.Type` sem
esperar exceções.

## Derived/Query Views (not persisted)

- **PagedResult<T>** (`src/UptimeX.Shared/PagedResult.cs`, usado por Domain e Application):
  `items`, `page` (≥ 1), `pageSize` (1–100, padrão 20), `totalItems`,
  `totalPages` (`ceil(totalItems / pageSize)`, 0 quando vazio).
- **Endpoint list filter**: `search` (nome ou URL, case-insensitive, curingas escapados), `groupId`
  ou `ungrouped=true` (mutuamente exclusivos), `isActive` opcional; ordenação fixa por `Name`
  ascendente e depois `Id` para desempate estável.
- **Group list**: paginado, ordenado por `Name` ascendente, com `endpointCount` derivado de
  endpoints não excluídos.

## Requirement Traceability

| Requirement | Model / rule |
| --- | --- |
| FR-001–FR-008 | Campos e defaults de `Endpoint`; validações de criação |
| FR-009 | `IsActive` + transição `SetActive` |
| FR-010, FR-023 | `Update` retorna Result e revalida todos os campos; só persiste após `Success` |
| FR-011–FR-012 | `IsDeleted`/`DeletedAtUtc`; `SoftDelete()` retorna Result e preserva referência histórica |
| FR-013–FR-015 | Consultas paginadas/filtradas e detalhe de `Endpoint` |
| FR-016–FR-017 | Campos, normalização e índice único de `EndpointGroup` |
| FR-018–FR-020 | FK composta, limpeza na exclusão de grupo, contagem e filtro por grupo |
| FR-021–FR-022 | Regras de isolamento por `TenantId`; ausência/acesso cruzado retorna `Error.NotFound` e 404 |
| FR-024 | Validações FluentValidation/Domain produzem `Error.Validation` com mensagens PT-BR por campo |
