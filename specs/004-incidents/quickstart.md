# Quickstart: Incidentes de Indisponibilidade

Guia de validação ponta a ponta da feature 004. Contratos em [contracts/openapi.yaml](./contracts/openapi.yaml);
modelo em [data-model.md](./data-model.md).

## Pré-requisitos

- .NET 10 SDK, Node.js 22 e Docker (Testcontainers e a pilha completa).
- Pilha da 003 funcionando (`docker compose --profile full up -d --build`).
- Para monitorar um destino local nos cenários manuais, `MONITORING_ALLOW_PRIVATE=true` (apenas em
  desenvolvimento) ou um destino público que você controle.

## 1. Testes automatizados

```bash
dotnet build UptimeX.sln
dotnet test tests/UptimeX.Domain.Tests
dotnet test tests/UptimeX.Application.Tests
dotnet test tests/UptimeX.Api.IntegrationTests
cd frontend && npm test -- --run && npx tsc --noEmit && npm run build
```

Os testes de integração usam o `MonitoringTestHost` da 003 (servidor-alvo local, relógio
controlável, ciclo de despacho manual). Esperado: tudo verde.

## 2. Cenários manuais (API)

Use o token de um usuário e um endpoint com intervalo de 30 s apontando para um destino que você
consiga ligar e desligar.

1. **Abertura (US1)**: derrube o destino. Após 3 falhas, `GET /api/v1/endpoints/{id}/incidents?status=open`
   mostra exatamente um incidente `Open`, com `startedAt` igual à **primeira** das 3 falhas
   (compare com `GET /api/v1/endpoints/{id}/checks`) e `failureMessage` preenchida.
2. **Sem duplicar**: aguarde mais verificações falhando; continua um único incidente aberto.
3. **Recuperação (US1)**: religue o destino. Em até uma verificação o incidente vira
   `ResolvedAutomatically`, com `endedAt` e `durationSeconds` coerentes; o endpoint volta a Online.
4. **Novo ciclo**: derrube de novo; abre-se um segundo incidente independente do primeiro.
5. **Listas e filtros (US2)**: `GET /api/v1/incidents` (mais recentes primeiro); teste `status`,
   `endpointId`, `from`/`to`, `page`/`pageSize`; `from` posterior a `to` → 400 com erro por campo.
6. **Resolução manual (US3)**: com um incidente aberto,
   `POST /api/v1/incidents/{id}/resolution` com `{ "description": "Causa: deploy" }` → 200,
   `ResolvedManually`, `resolvedBy` e `description`. Repita → 409 `incident_already_closed`;
   descrição vazia → 400. Com o destino ainda fora do ar, **nenhum novo incidente** é aberto até
   ele voltar a Online e cair de novo (FR-010).
7. **Descrição pós-incidente**: `PUT /api/v1/incidents/{id}/description` em um incidente
   `ResolvedAutomatically` salva o texto sem alterar início, fim ou situação.
8. **Pausa e reativação (US5)**: com incidente aberto, `PATCH /endpoints/{id}/status`
   `{ "isActive": false }` → o incidente continua `Open` e aparece com `monitoringPaused = true`.
   Reative: o incidente vira `ClosedByReactivation` e o endpoint, Aguardando.
9. **Exclusão**: `DELETE /endpoints/{id}` com incidente aberto → o incidente vira
   `ClosedByDeletion` e continua em `GET /incidents`; `GET /endpoints/{id}/incidents` → 404.
10. **Disponibilidade (US4)**: `GET /endpoints/{id}/availability?from=...&to=...` e
    `GET /incidents/availability`. Sem incidentes → `100`; sem tempo monitorado → `null`.
11. **Isolamento**: com o token de outra organização, `GET/POST/PUT` de um incidente alheio → 404
    idêntico ao inexistente; as listas dela nunca mostram incidentes alheios.
12. **Reinício**: com incidente aberto, `docker compose restart api`; continua um único aberto e a
    duração segue crescendo.

## 3. Cenários manuais (interface, `http://localhost:5173`)

1. Detalhes do endpoint Offline: destaque do incidente em andamento com a duração, botão
   "Resolver incidente" (modal com descrição obrigatória, máximo 1.000 caracteres), histórico de
   incidentes e cartão de disponibilidade (24 h, 7 d, 30 d).
2. Página "Incidentes": filtros por situação, endpoint e período; paginação; estados de
   carregamento, vazio e erro; descrição exibida como texto simples.

## 4. Desempenho (SC-005)

Um teste de integração insere 100.000 incidentes (e pausas) em uma organização e mede a lista
paginada e a disponibilidade da organização, esperando < 1 s cada.

## 5. Logs (SC-008)

Os eventos `IncidentOpened`, `IncidentClosed` e `IncidentDescriptionUpdated` registram apenas
identificadores e a situação. O teste de higiene de logs confirma a ausência de URL, mensagem de
falha, descrição e tokens.

## 6. Encerrar

```bash
docker compose --profile full down
```

## Resultados da validação

Executado em 2026-12-22 com `docker compose --profile full up -d --build` (`MONITORING_ALLOW_PRIVATE=true`)
e um destino local controlável (200/500).

- Testes automatizados: Domain 122, Application 166, Api.IntegrationTests 188 (1 manual ignorado),
  frontend 114; `dotnet build` sem avisos, `tsc` e `vite build` verdes.
- Cenário 1 (abertura): um incidente `Open` com `startedAt` igual à primeira falha da sequência.
- Cenário 3 (recuperação): virou `ResolvedAutomatically` na verificação seguinte ao religar o destino.
- Cenário 8 (pausa/reativação): `PATCH status` retornou 200 nos dois sentidos.
- Cenário 10 (disponibilidade): endpoint e organização retornaram valores coerentes
  (7 s de 107 s monitorados online → 6,54%).
- Cenário 11 (isolamento): id inexistente/alheio retorna 404.
- Não exercitados manualmente (cobertos por testes automatizados): 6, 7, 9, 12 e a interface web.
