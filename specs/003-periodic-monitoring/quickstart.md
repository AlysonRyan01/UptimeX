# Quickstart: validar o monitoramento periódico

Guia de validação ponta a ponta da feature 003. Contrato em [contracts/openapi.yaml](./contracts/openapi.yaml);
modelo em [data-model.md](./data-model.md); decisões em [research.md](./research.md).

## Pré-requisitos

- .NET 10 SDK, Node.js 22, Docker (PostgreSQL via Testcontainers e `docker compose`).
- Feature 002 funcionando (cadastro/login).

## 1. Testes automatizados

```bash
dotnet build UptimeX.sln
dotnet test UptimeX.sln
cd frontend && npm ci && npm test -- --run && npm run build
```

Esperado: tudo verde. Os testes de integração usam `Monitoring:Enabled=false` e acionam o
despachante e os workers diretamente com relógio controlável, sem esperar intervalos reais, e um
servidor Kestrel local como destino (`Monitoring:AllowPrivateDestinations=true`). Os testes de
bloqueio rodam com a proteção ligada.

## 2. Subir a pilha

```bash
docker compose --profile full up -d --build
```

Variáveis de ambiente (seção `Monitoring`, via `Monitoring__*`): `FailureThreshold` (3),
`RetentionDays` (30), `MaxConcurrency` (20), `ManualChecksPerMinute` (10). Para validar contra
um destino local em desenvolvimento, defina `Monitoring__AllowPrivateDestinations=true`
(recusado fora de Development).

## 3. Cenários manuais

Com um usuário autenticado (registre em `http://localhost:5173`):

| # | Cenário | Passos | Esperado |
| --- | --- | --- | --- |
| 1 | Primeira verificação (US1/US2) | Cadastre um endpoint ativo para uma URL pública estável | Estado `Aguardando`; em até 30 s vira `Online` e o histórico mostra 1 verificação automática com código e tempo |
| 2 | Offline após falhas (US2) | Cadastre um endpoint para uma URL pública inexistente com intervalo 30 s | Falhas consecutivas sobem a cada verificação; na 3ª vira `Offline` com mensagem do motivo |
| 3 | Recuperação (US2) | Aponte (edite) para uma URL saudável | A primeira verificação com sucesso volta o estado a `Online` e zera as falhas |
| 4 | Pausar e reativar (US2/US4) | Desative e reative o endpoint | Desativado: `Pausado`, sem novas verificações; reativado: `Aguardando` e nova verificação em até 30 s |
| 5 | Mudança de intervalo (US4) | Edite o intervalo de 300 s para 30 s | O ritmo passa a 30 s sem reiniciar nada |
| 6 | Histórico e filtros (US3) | Abra os detalhes; filtre por período, resultado e código | Lista paginada e resumo (total, taxa de sucesso, tempo médio) coerentes com o filtro |
| 7 | Verificar agora | Clique em "Verificar agora" | Resposta imediata; em segundos aparece uma verificação marcada como manual; clique repetido durante a execução é recusado com mensagem clara; mais de 10 por minuto devolve 429 com tempo de espera |
| 8 | Destino bloqueado (US5) | Cadastre `http://127.0.0.1:8080`, `http://169.254.169.254` e `http://[::1]` | Cada verificação falha com "destino não permitido"; nenhuma conexão é aberta |
| 9 | Isolamento (US5) | Com outro usuário, acesse `/endpoints/{id}/checks` e `POST` do primeiro | 404 idêntico ao de um id inexistente |
| 10 | Reinício (US4) | `docker compose restart api` | As verificações retomam sozinhas, sem rajada de atrasadas e sem duplicatas |
| 11 | Duas instâncias (US4) | Suba duas instâncias da API contra o mesmo banco | Cada endpoint tem exatamente uma verificação por intervalo |
| 12 | Higiene de logs | Inspecione os logs da API | Sem URLs com credenciais, cabeçalhos, corpo nem segredos |

## 4. Verificação de retenção

Teste de integração: insere verificações com data anterior a `RetentionDays`, executa
`RetentionPurger` e confirma que somente as expiradas somem e que o estado dos endpoints permanece.

## 5. Encerrar

```bash
docker compose --profile full down
```

## Resultados da validação (2026-12-22)

- `dotnet test UptimeX.sln`: Domain 111, Application 124, Api.IntegrationTests 160 (1 teste de carga
  manual ignorado por padrão) — todos verdes. `npm test`: 82 testes, `tsc` e `vite build` limpos.
- Pilha real (`docker compose --profile full up -d --build`, via nginx em `:5173`):
  - Cenário 1: endpoint público ficou `Online` na primeira passada (~5 s); histórico com origem automática.
  - Cenário 2: destinos internos (`http://frontend/`, `http://169.254.169.254/...`) falharam com
    "destino não permitido" e, após 3 falhas, o estado foi `Offline`.
  - Cenário 7: `POST …/checks` → 202; verificação aparece como `Manual` no histórico.
  - Cenário 10: após `docker compose restart api` o total de verificações não mudou (sem rajada).
  - Cenário 12: nenhuma URL do destino apareceu nos logs da API.
  - Cenários 3–6, 9 e 11 cobertos por testes de integração (relógio controlável, duas instâncias
    sobre o mesmo banco, isolamento entre organizações).
- Carga (T078): reivindicação de 1.000 endpoints vencidos < 500 ms e consulta de vencidos em regime
  < 50 ms; com 1.000 endpoints a 30 s e relógio real durante ~80 s, 2.000 amostras com desvio p95 de
  4,56 s (limite 10 s). O primeiro teste de carga revelou que a passada do despachante estava limitada
  à capacidade da fila (~8 verificações/s); corrigido para continuar reivindicando conforme os workers
  liberam vagas.
