# Data Model: Dashboard

Nenhuma entidade ou tabela nova. `DashboardDto` é calculado a cada consulta.

## DashboardDto

| Campo | Tipo | Regra |
|---|---|---|
| `generatedAtUtc` | data/hora | momento do cálculo |
| `period` | `24h` \| `7d` \| `30d` | padrão `24h` |
| `from`, `to` | data/hora | janela considerada |
| `endpoints` | `{ total, online, offline, waiting, paused }` | não excluídos; soma dos quatro = total |
| `availabilityPercent` | número ou null | regra da 004, 2 casas; null = "Sem dados" |
| `averageResponseTimeMs` | número ou null | média das verificações com resposta no período, endpoints não excluídos |
| `activeIncidentCount` | inteiro | incidentes `Open`, inclusive pausados |
| `activeIncidents` | até 10 | `id, endpointId, endpointName, startedAtUtc, durationSeconds, failureReason, monitoringPaused` |
| `recentChecks` | até 20 | `id, endpointId, endpointName, startedAtUtc, isSuccess, statusCode, responseTimeMs, failureMessage, origin` |

Validação: `period` fora dos três valores → 400 com erro no campo `period`.

## Índice novo

`IX_check_results_tenant_started`: `(tenant_id, started_at_utc DESC) INCLUDE (endpoint_id, response_time_ms)`,
migração `AddDashboardIndex`.

## Estado em memória

Registro por instância: `connectionId → (userId, sessionId)`, usado só para encerrar conexões de
sessões inválidas. Não é persistido.
