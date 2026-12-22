# Quickstart Validation Guide: Cadastro e Gerenciamento de APIs

**Feature**: `001-api-endpoint-management` | **Date**: 2026-12-22

Guia de validação ponta a ponta da entrega. Os artefatos de referência são
[spec.md](./spec.md), [data-model.md](./data-model.md) e
[contracts/openapi.yaml](./contracts/openapi.yaml).

## Prerequisites

- .NET SDK 10 (`dotnet --version` → `10.x`)
- Node.js 22 LTS e npm 10+
- Docker Desktop em execução (PostgreSQL local e Testcontainers)
- Portas livres: `5432` (PostgreSQL), `5080` (API), `5173` (frontend)

## 1. Testes automatizados (cenário principal)

```powershell
# Backend: domínio, aplicação e integração com PostgreSQL real via Testcontainers
dotnet test UptimeX.sln

# Frontend: componentes, formulários e estados com MSW
cd frontend
npm ci
npm test -- --run
npm run build
```

**Expected outcomes**

- Backend: todos os testes passam, incluindo os de integração que sobem um container PostgreSQL e
  provam isolamento entre dois tenants.
- Testes de Domain/Application provam o Result pattern: validações retornam `Failure` com
  `ErrorType.Validation` e `errors` por campo, ausência/acesso cruzado retorna `NotFound`, nome de
  grupo duplicado retorna `Conflict`, sucessos retornam `Success` com valor e nenhum desses fluxos
  lança exceção.
- Testes de integração da API confirmam o mapeamento externo inalterado: 400 com `errors`, 404
  genérico para recurso inexistente/de outro tenant, 409 com `code: group_name_conflict` e 500
  genérico com `traceId` apenas para falha inesperada simulada.
- Frontend: todos os testes passam e o build de produção conclui sem erros de TypeScript.
- O workflow `.github/workflows/ci.yml` executa os mesmos passos em pull requests.

## 2. Preparar ambiente local

```powershell
# Sobe o PostgreSQL (e demais serviços definidos no compose)
docker compose up -d postgres

# Aplica as migrações no banco de desenvolvimento
dotnet ef database update `
  --project src/UptimeX.Infrastructure `
  --startup-project src/UptimeX.Api

# Inicia a API (Development habilita o handler de desenvolvimento)
dotnet run --project src/UptimeX.Api
```

Em outro terminal:

```powershell
cd frontend
Copy-Item .env.development.example .env.development
npm run dev
```

- API e Swagger: `http://localhost:5080` e `http://localhost:5080/swagger`
- Frontend: `http://localhost:5173`

**Autenticação em Development**: com `DevAuth:Enabled=true` em `appsettings.Development.json`, a
API aceita os headers `X-Dev-Tenant-Id` e `X-Dev-User-Id` (UUIDs). O frontend lê
`VITE_DEV_AUTH=true`, `VITE_DEV_TENANT_ID` e `VITE_DEV_USER_ID` de `.env.development` e envia esses
headers apenas em modo de desenvolvimento. Fora de Development o handler não é registrado e a API
exige JWT Bearer emitido pela funcionalidade de autenticação.

## 3. Validar API (fluxo P1–P3)

```powershell
$base = "http://localhost:5080/api/v1"
$tenantA = @{
  "X-Dev-Tenant-Id" = "11111111-1111-1111-1111-111111111111"
  "X-Dev-User-Id"   = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
  "Content-Type"    = "application/json"
}

# Criar grupo (P3) -> 201
$group = Invoke-RestMethod -Method Post -Uri "$base/groups" -Headers $tenantA `
  -Body '{"name":"Producao","description":"APIs de producao"}'

# Criar endpoint com padrões (P1) -> 201, isActive=true, interval=300, timeout=30, codes=[200]
$endpoint = Invoke-RestMethod -Method Post -Uri "$base/endpoints" -Headers $tenantA `
  -Body '{"name":"Health Check","url":"https://api.exemplo.com/health","method":"GET"}'

# Criar endpoint com configuração personalizada e grupo -> 201
$customBody = @{
  name = "API de Pagamentos"
  url = "https://pagamentos.exemplo.com/health"
  method = "GET"
  intervalSeconds = 60
  timeoutSeconds = 10
  expectedStatusCodes = @(200, 204)
  groupId = $group.id
} | ConvertTo-Json
$custom = Invoke-RestMethod -Method Post -Uri "$base/endpoints" -Headers $tenantA -Body $customBody

# Listar com busca, filtro por grupo, estado e paginação (P1)
$page = Invoke-RestMethod -Uri "$base/endpoints?search=pagamentos&groupId=$($group.id)&isActive=true&page=1&pageSize=20" -Headers $tenantA

# Filtrar sem grupo
$ungrouped = Invoke-RestMethod -Uri "$base/endpoints?ungrouped=true" -Headers $tenantA

# Editar endpoint (P2) -> 200
$updateBody = @{
  name = "API de Pagamentos v2"
  url = "https://pagamentos.exemplo.com/health"
  method = "HEAD"
  intervalSeconds = 120
  timeoutSeconds = 15
  expectedStatusCodes = @(200, 204, 301)
  groupId = $group.id
} | ConvertTo-Json
Invoke-RestMethod -Method Put -Uri "$base/endpoints/$($custom.id)" -Headers $tenantA -Body $updateBody

# Desativar e reativar sem excluir (P2) -> 200
Invoke-RestMethod -Method Patch -Uri "$base/endpoints/$($custom.id)/status" -Headers $tenantA `
  -Body '{"isActive":false}'
Invoke-RestMethod -Method Patch -Uri "$base/endpoints/$($custom.id)/status" -Headers $tenantA `
  -Body '{"isActive":true}'

# Excluir grupo: endpoints permanecem sem grupo (P3) -> 204
Invoke-RestMethod -Method Delete -Uri "$base/groups/$($group.id)" -Headers $tenantA
$afterDelete = Invoke-RestMethod -Uri "$base/endpoints/$($custom.id)" -Headers $tenantA
# Expected: $afterDelete.group == null
```

**Isolamento entre tenants (SC-003)**

```powershell
$tenantB = @{
  "X-Dev-Tenant-Id" = "22222222-2222-2222-2222-222222222222"
  "X-Dev-User-Id"   = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"
}

# GET, PUT, PATCH status e DELETE do endpoint do tenant A com credenciais do tenant B -> 404
try {
  Invoke-RestMethod -Uri "$base/endpoints/$($endpoint.id)" -Headers $tenantB
} catch {
  $_.Exception.Response.StatusCode.value__  # Expected: 404
}

# Lista do tenant B não contém endpoints do tenant A
$listB = Invoke-RestMethod -Uri "$base/endpoints" -Headers $tenantB
# Expected: $listB.totalItems == 0
```

**Validações (SC-002)**

| Caso | Exemplo de payload | Resultado esperado |
| --- | --- | --- |
| URL inválida | `url: "ftp://invalida"` | 400 com erro no campo `url` |
| Timeout > intervalo | `intervalSeconds: 30, timeoutSeconds: 60` | 400 com erro no campo `timeoutSeconds` |
| Código fora do intervalo | `expectedStatusCodes: [99]` | 400 com erro no campo `expectedStatusCodes` |
| Código duplicado | `expectedStatusCodes: [200, 200]` | 400 com erro no campo `expectedStatusCodes` |
| Método inválido | `method: "TRACE"` | 400 com erro no campo `method` |
| Grupo inexistente/de outro tenant | `groupId` de outro tenant | 400 no campo `groupId`, sem revelar existência |
| Nome de grupo duplicado | mesmo nome com caixa diferente | 409 com `code: group_name_conflict` |
| Grupo e `ungrouped` juntos | `?groupId=...&ungrouped=true` | 400 de validação de query |

Verifique também em `GET /swagger/v1/swagger.json` que o contrato publicado corresponde a
[contracts/openapi.yaml](./contracts/openapi.yaml).

## 4. Validar interface (P1–P3)

1. Abra `http://localhost:5173/endpoints`.
2. **P1**: clique em "Novo endpoint", salve com os valores padrão e confirme que o endpoint aparece
   na lista como ativo, com intervalo de 5 minutos, timeout de 30 s e código esperado 200. Crie um
   endpoint personalizado, teste busca, filtros por grupo/estado e paginação.
3. **P2**: abra os detalhes, edite um campo, salve e confirme a atualização imediata na lista e nos
   detalhes. Desative/reative o monitoramento e observe o badge de estado. Exclua um endpoint,
   cancele a confirmação (nada muda) e repita confirmando (some da lista).
4. **P3**: em `/groups`, crie grupos, renomeie, atribua e mova endpoints, filtre a lista por grupo e
   por "Sem grupo". Exclua um grupo com endpoints e confirme que os endpoints continuam existentes,
   agora sem grupo.
5. **Estados vazios/erros**: busque por termo inexistente, tente salvar formulário inválido e
   confirme mensagens de erro em PT-BR por campo, sem perda dos valores digitados.
6. **Isolamento visual**: com `VITE_DEV_TENANT_ID` alterado para o tenant B e reiniciando o Vite,
   confirme que endpoints/grupos do tenant A não aparecem.

## 5. Critérios de aceite globais

- [x] SC-001: cadastro com configuração padrão concluído em menos de 1 minuto.
- [x] SC-002: 100% dos casos inválidos rejeitados com campo e regra, sem persistência parcial.
- [x] SC-003: 100% dos acessos cruzados entre tenants negados com 404.
- [x] SC-004: mutações refletidas na lista/detalhes na consulta seguinte sem reload manual.
- [x] SC-005: criar grupo, atribuir endpoint e filtrar em menos de 30 segundos.
- [x] SC-006: excluir grupo preserva 100% dos endpoints como "sem grupo".
- [x] SC-007: busca/filtro com 1.000 endpoints localiza e lista em menos de 5 segundos.

**Registro de validação (2026-12-22)**

- `dotnet test UptimeX.sln`: Domain 53/53, Application 47/47, API Integration 32/32 aprovados
  (inclui Testcontainers PostgreSQL, isolamento entre tenants, contrato OpenAPI, 500 com
  `traceId` e escala com 1.000 endpoints).
- `npm ci`, `npm test -- --run` (32/32) e `npm run build` no `frontend/`: aprovados.
- Fluxo P1–P3 executado contra API local + PostgreSQL do compose, via script de validação:
  criação de grupo/endpoints, defaults, personalização, busca/filtros/paginação, edição,
  ativação/desativação, conflito 409, exclusão de grupo preservando endpoint, exclusão lógica
  de endpoint, tabela de validações 400/409, isolamento entre tenants (404) e Swagger com 5 paths.
- Frontend dev server (`http://127.0.0.1:5173`) servindo a SPA e proxy `/api` para a API local: OK.
- `docker compose config`: OK; builds de `src/UptimeX.Api/Dockerfile` e `frontend/Dockerfile`: OK;
  YAML de `.github/workflows/ci.yml`: OK.
- Checklist de simplicidade (seção 6): revisado e confirmado.

**Fora do escopo desta validação**: execução de verificações HTTP, disponibilidade/latência,
dashboard, histórico, incidentes e notificações — não devem existir efeitos observáveis dessas
funcionalidades nesta entrega.

## 6. Checklist de simplicidade (revisão de código)

- [x] Nenhum MediatR, AutoMapper, repositório genérico, Specification, eventos de domínio,
  pipeline behaviors, decorators ou cache.
- [x] Interfaces restritas a `IEndpointRepository`, `IEndpointGroupRepository`, `IUnitOfWork`
  simples (`SaveChangesAsync`) e `ICurrentUser`; handlers, validadores, serviços e entidades são
  classes concretas `sealed`.
- [x] Um handler por caso de uso, injetado diretamente no controller; controllers retornam DTOs de
  Application e usam os contracts da API apenas para entrada.
- [x] Exatamente os seis projetos obrigatórios no backend: Domain, Shared, Application,
  Infrastructure, API e Tests; `UptimeX.Shared` é folha sem dependências e contém apenas primitivos
  transversais (como `PagedResult<T>`), sem regras de negócio.
- [x] Frontend sem Redux, Zustand, biblioteca de UI ou design system; estado do servidor via
  TanStack Query e componentes de UI apenas quando reutilizados.
- [x] Qualquer abstração ou dependência nova possui justificativa concreta registrada no PR.
