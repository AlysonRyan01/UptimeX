# Data Model: Monitoramento Periódico de Endpoints

Duas tabelas novas no PostgreSQL, ambas escopadas por `TenantId` (= `Organization.Id`). Nenhuma
coluna é adicionada a `endpoints` (feature 001). Convenções: ids `uuid` v7, horários em `timestamptz`
(UTC), enums persistidos como texto (nome), como nas features anteriores.

## Enums (Domain)

| Enum | Valores |
| --- | --- |
| `EndpointHealthState` (armazenado) | `Waiting`, `Online`, `Offline` |
| `EndpointHealthState` (exposto) | os três acima + `Paused` (derivado de `Endpoint.IsActive = false`; nunca armazenado) |
| `CheckOrigin` | `Automatic`, `Manual` |
| `CheckFailureCategory` | `UnexpectedStatusCode`, `Timeout`, `ConnectionFailed`, `DnsFailure`, `TlsFailure`, `BlockedDestination`, `InternalError` |

## CheckResult (`check_results`)

Registro imutável de uma execução. Escrito uma única vez, nunca atualizado.

| Campo | Tipo | Obrigatório | Regras |
| --- | --- | --- | --- |
| `Id` | `uuid` | Sim | PK (v7, ordenável no tempo) |
| `TenantId` | `uuid` | Sim | Organização dona (copiada do endpoint) |
| `EndpointId` | `uuid` | Sim | Endpoint verificado; **sem FK** (log de escrita intensa; endpoints não são apagados fisicamente) |
| `Origin` | `text` | Sim | `Automatic` ou `Manual` |
| `StartedAtUtc` | `timestamptz` | Sim | Início da verificação |
| `DurationMs` | `int` | Sim | Duração total ≥ 0 (limitada ao timeout + folga) |
| `IsSuccess` | `bool` | Sim | Resultado da avaliação |
| `StatusCode` | `int` | Não | 100–599; ausente quando não houve resposta |
| `ResponseTimeMs` | `int` | Não | ≥ 0; início da requisição até os cabeçalhos; ausente sem resposta |
| `FailureCategory` | `text` | Não | Obrigatório quando `IsSuccess = false`; nulo no sucesso |
| `FailureMessage` | `varchar(200)` | Não | PT-BR, fixa por categoria (sem texto do destino); nulo no sucesso |

**Invariantes**: `IsSuccess = true` ⇒ `StatusCode` presente, `ResponseTimeMs` presente e
`FailureCategory/FailureMessage` nulos; `IsSuccess = false` ⇒ `FailureCategory` presente;
`StatusCode` ausente ⇒ categoria ≠ `UnexpectedStatusCode`; nenhuma coluna guarda corpo, cabeçalhos,
IP resolvido ou URL.

**Índices**: `IX_check_results_endpoint_started (EndpointId, StartedAtUtc DESC)`,
`IX_check_results_endpoint_success_started (EndpointId, IsSuccess, StartedAtUtc DESC)`,
`IX_check_results_started (StartedAtUtc)` (limpeza). Consultas sempre incluem `TenantId` e
`EndpointId` resolvido por tenant.

## EndpointHealth (`endpoint_health`)

Estado atual e controle de execução de um endpoint. Uma linha por endpoint, criada de forma
preguiçosa pelo despachante na primeira reivindicação (sem linha = `Waiting` sem execução).

| Campo | Tipo | Obrigatório | Regras |
| --- | --- | --- | --- |
| `EndpointId` | `uuid` | Sim | PK (sem FK, ver acima) |
| `TenantId` | `uuid` | Sim | Organização dona |
| `State` | `text` | Sim | `Waiting` (padrão), `Online`, `Offline` |
| `ConsecutiveFailures` | `int` | Sim | ≥ 0; zera em qualquer sucesso e no reset |
| `LastCheckStartedAtUtc` | `timestamptz` | Não | Início da última verificação (qualquer origem) |
| `LastCheckSucceeded` | `bool` | Não | Resultado da última verificação |
| `LastStatusCode` | `int` | Não | Código da última verificação |
| `LastResponseTimeMs` | `int` | Não | Tempo da última verificação |
| `LastFailureMessage` | `varchar(200)` | Não | Mensagem da última falha (limpa no sucesso) |
| `LastStateChangedAtUtc` | `timestamptz` | Não | Quando o `State` mudou pela última vez |
| `LastScheduledStartedAtUtc` | `timestamptz` | Não | Início da última verificação **automática** (base do vencimento); o pedido manual não altera |
| `LeaseUntilUtc` | `timestamptz` | Não | Trava de execução; vigente quando > agora |
| `LeaseToken` | `uuid` | Não | Identifica quem detém a trava |

**Índices**: `IX_endpoint_health_tenant (TenantId)`; o despachante usa o índice de `endpoints` por
ativo/excluído e a PK de `endpoint_health` no `LEFT JOIN`.

### Estado exposto (`EndpointHealthDto.State`)

```text
endpoint.IsActive = false ........................ Paused
sem linha OU State = Waiting ....................... Waiting
State = Online ..................................... Online
State = Offline .................................... Offline
```

### Transições (domínio — `EndpointHealth`)

```text
RecordResult(sucesso)                        → Online, ConsecutiveFailures = 0
                                               (LastStateChangedAtUtc atualizado se o estado mudou)
RecordResult(falha), falhas+1 <  limite      → mantém Online/Waiting, ConsecutiveFailures + 1
RecordResult(falha), falhas+1 >= limite      → Offline (LastStateChangedAtUtc se mudou)
Reset (reativação)                           → Waiting, ConsecutiveFailures = 0,
                                               LastScheduledStartedAtUtc = null (nova verificação em ≤ 30 s)
Offline + sucesso                            → Online imediatamente
```

`RecordResult` sempre atualiza `LastCheck*`; o limite é recebido por parâmetro (vem de
`MonitoringOptions`) e nunca persistido. Desativar não altera a linha (preserva a última
verificação); a visão derivada passa a `Paused`. Excluir o endpoint não apaga a linha: ela deixa de
ser reivindicada e de ser exposta (endpoint excluído → 404).

## Relacionamentos

- Endpoint 1 ── 0..1 EndpointHealth (por `EndpointId`, sem FK).
- Endpoint 1 ── N CheckResult (por `EndpointId`, sem FK; preservado após exclusão lógica, FR-021).
- Organization.Id ↔ `TenantId` das duas tabelas (lógico, como em `Endpoints`).

## Política de monitoramento (`MonitoringOptions`, configuração — não persistida)

| Campo | Padrão | Faixa |
| --- | --- | --- |
| `FailureThreshold` | 3 | 1–10 |
| `RetentionDays` | 30 | 1–365 |
| `MaxConcurrency` | 20 | 1–200 |
| `DispatchIntervalSeconds` | 5 | 1–60 |
| `LeaseGraceSeconds` | 30 | 5–300 |
| `ManualChecksPerMinute` | 10 | 1–120 |
| `MaxResponseHeadersKilobytes` | 16 | 1–64 |
| `AllowPrivateDestinations` | `false` | só `Development`/testes |

## Operações transacionais

- **Reivindicação (despachante)**: uma transação: seleciona vencidos com `FOR UPDATE OF e SKIP
  LOCKED`, faz upsert de `endpoint_health` gravando trava e `LastScheduledStartedAtUtc`, confirma;
  só depois enfileira (falha ao enfileirar → a trava expira e o endpoint é refeito).
- **Reivindicação manual**: um `UPDATE … WHERE LeaseUntilUtc IS NULL OR LeaseUntilUtc <= agora`
  (com upsert se não houver linha); 0 linhas afetadas ⇒ `check_in_progress`.
- **Registro do resultado**: uma transação: insere `check_results`, trava a linha de saúde
  (`FOR UPDATE`), aplica `RecordResult`, zera `LeaseUntilUtc/LeaseToken` e confirma. O resultado é
  inserido uma única vez por execução.
- **Reativação**: `SetEndpointStatus` chama `Reset` na mesma unidade de trabalho que altera
  `IsActive`.
- **Limpeza**: lotes de `DELETE` por `StartedAtUtc < agora - RetentionDays`, fora de transação única.

## Consultas de leitura

- **Lista/detalhes de endpoints**: `endpoints LEFT JOIN endpoint_health` filtrado por tenant; o
  filtro `state` traduz `Paused` para `IsActive = false`, e os demais estados para `IsActive = true`
  + (`State` ou ausência de linha para `Waiting`).
- **Histórico**: `check_results` por `TenantId` + `EndpointId` + filtros, ordenado por
  `StartedAtUtc DESC, Id DESC`, mais uma agregação (`COUNT`, `COUNT(*) FILTER (WHERE IsSuccess)`,
  `AVG(ResponseTimeMs)`) sobre o mesmo filtro.
