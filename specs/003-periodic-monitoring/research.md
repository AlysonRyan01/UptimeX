# Research: Monitoramento Periódico de Endpoints

Decisões técnicas que resolvem o desenho da feature 003. Não restaram itens
`NEEDS CLARIFICATION`. Os valores numéricos abaixo são padrões configuráveis na seção `Monitoring`.

## R1. Agendamento: despachante único no Quartz, derivado do banco

- **Decision**: um job do Quartz (`DispatchChecksJob`, `[DisallowConcurrentExecution]`, trigger
  simples a cada 5 s, `RAMJobStore`) chama `CheckDispatcher`, que consulta o banco por endpoints
  vencidos e os entrega aos workers. Um segundo job (`PurgeChecksJob`, cron diário) apaga o
  histórico expirado. Não há um trigger por endpoint.
- **Rationale**: Quartz é exigido pela constituição, mas o estado de agendamento precisa ser a
  fonte de verdade no PostgreSQL para satisfazer reinício (FR-009), mudança de intervalo na hora
  (FR-006) e várias instâncias (FR-007) sem sincronizar um agendador em memória com o cadastro.
  Com 5 s de cadência a primeira verificação de um endpoint novo acontece em ≤ 5 s + tempo de
  execução (< 30 s exigidos, FR-006) e a precisão em regime fica ± 5 s (< ±10 s, SC-001).
- **Alternatives considered**: (a) um trigger por endpoint com `AdoJobStore` clusterizado: tabelas
  `QRTZ_*`, sincronização a cada criar/editar/pausar/excluir e reconciliação complexa; (b)
  `RAMJobStore` com um trigger por endpoint recriado no boot: não deduplica entre instâncias e
  perde edições concorrentes; (c) `PeriodicTimer` sem Quartz: viola a stack obrigatória.

## R2. Vencimento e reivindicação (sem rajada, sem duplicidade)

- **Decision**: um endpoint está vencido quando é ativo, não excluído, não tem trava vigente e
  `LastScheduledStartedAtUtc IS NULL OR LastScheduledStartedAtUtc + IntervalSeconds <= agora`. O
  despachante reivindica em uma transação curta:
  `SELECT … FROM endpoints e LEFT JOIN endpoint_health h … WHERE <vencido> ORDER BY
  COALESCE(h.LastScheduledStartedAtUtc, e.CreatedAtUtc) LIMIT @livre FOR UPDATE OF e SKIP LOCKED`,
  faz upsert da linha de saúde gravando `LeaseUntilUtc = agora + timeout + folga (30 s)`,
  `LeaseToken` e `LastScheduledStartedAtUtc = agora`, confirma e só então enfileira. O lote é limitado
  pela capacidade livre dos workers.
- **Rationale**: o vencimento usa o intervalo *atual* do endpoint, então editar de 300 s para 60 s
  vale na próxima passada (US4-4) sem recalcular nada. Como só se compara com a última execução
  agendada, uma parada longa gera no máximo **uma** verificação imediata por endpoint, sem fila de
  atrasadas (FR-009). `SKIP LOCKED` evita que duas instâncias disputem a mesma linha (FR-007) e a
  trava expirada (queda do processo) devolve o endpoint à fila sozinha. Ordenar por atraso distribui
  a carga; o lote limitado por capacidade evita enfileirar mais do que os workers consomem (FR-010).
- **Alternatives considered**: coluna `NextCheckAt` mantida pelos handlers da 001 (exige recalcular
  em cada edição/pausa e acopla a 001 ao monitoramento); advisory lock global (serializa tudo);
  `UPDATE … RETURNING` sem `SKIP LOCKED` (instâncias bloqueiam umas às outras).

## R3. Execução: fila em processo e pool limitado de workers

- **Decision**: `CheckWorkQueue` (`Channel<CheckWork>` limitado a 2× a concorrência, `Wait` no
  despachante) consumida por `CheckWorkerService` (`BackgroundService`) com `MaxConcurrency`
  workers (padrão 20). Cada item chama `RunCheckHandler`, que carrega o endpoint, chama
  `IEndpointProbe`, avalia o resultado no domínio e grava verificação + estado numa transação. Um
  `try/catch` por item grava `InternalError` e garante que o worker continue.
- **Rationale**: isolamento entre endpoints (FR-008) e limite de carga (FR-010); sem broker. O
  timeout é por requisição (`CancellationTokenSource.CancelAfter(timeout do endpoint)`), então uma
  verificação nunca excede o timeout configurado (FR-005) e um destino lento ocupa apenas um worker.
- **Alternatives considered**: `Task.Run` por endpoint sem limite (estoura sockets e memória);
  RabbitMQ para execuções (não é notificação; complexidade sem necessidade em instância única).

## R4. Proteção contra SSRF na conexão

- **Decision**: o `HttpClient` do monitoramento usa `SocketsHttpHandler` com `UseProxy=false`,
  `AllowAutoRedirect=false`, `AutomaticDecompression=None`, `UseCookies=false`,
  `MaxResponseHeadersLength` pequeno, `PooledConnectionLifetime` curto (2 min) e um `ConnectCallback`
  próprio que (1) resolve o host com `Dns.GetHostAddressesAsync` (ou usa o IP literal), (2) rejeita
  se **qualquer** endereço for bloqueado, (3) conecta por `Socket` diretamente ao IP já validado e
  devolve o `NetworkStream`. O TLS continua usando o nome original (SNI e validação de certificado
  pelo handler). `DestinationGuard.IsBlocked(IPAddress)` é uma função pura que cobre loopback
  (`127/8`, `::1`), privados (`10/8`, `172.16/12`, `192.168/16`), CGNAT (`100.64/10`), link-local
  (`169.254/16`, incluindo `169.254.169.254`, e `fe80::/10`), unique-local (`fc00::/7`), multicast,
  não especificado (`0.0.0.0`, `::`), broadcast, `192.0.0.0/24`, documentação/benchmark e endereços
  IPv4 mapeados em IPv6 (normalizados antes da checagem).
- **Rationale**: validar o IP efetivamente usado na conexão elimina DNS rebinding e o ataque de nomes
  com vários registros (FR-019); como os redirecionamentos não são seguidos, não há segundo salto para
  validar. Bloqueado → falha `BlockedDestination` ("destino não permitido") sem abrir socket.
- **Alternatives considered**: validar só no cadastro ou resolver antes e conectar depois (vulnerável
  a rebinding); proxy de saída dedicado (infraestrutura extra); lista de domínios permitidos (quebra o
  propósito do produto).
- **Toggle de desenvolvimento**: `Monitoring:AllowPrivateDestinations` (padrão `false`); habilitá-lo
  fora de `Development`/testes **falha o startup**, no mesmo padrão do `DevAuth`.

## R5. Avaliação do resultado e categorias de falha

- **Decision**: sucesso = resposta recebida no tempo e `statusCode ∈ ExpectedStatusCodes`
  (`Endpoint.Evaluate`). Categorias: `UnexpectedStatusCode`, `Timeout`, `ConnectionFailed`,
  `DnsFailure`, `TlsFailure`, `BlockedDestination`, `InternalError`, cada uma com mensagem PT-BR fixa
  (sem detalhes do destino). O tempo de resposta vai do início da requisição até os cabeçalhos
  (`HttpCompletionOption.ResponseHeadersRead`); o corpo **não é lido**: a resposta é descartada
  (`Dispose`), o que encerra a conexão e respeita FR-004 e o caso de respostas enormes.
- **Rationale**: simples, determinístico e sem armazenar nada do destino. A mensagem nunca ecoa
  texto do servidor remoto (evita injeção de conteúdo/log). Métodos com corpo (POST/PUT/PATCH) enviam
  corpo vazio.
- **Alternatives considered**: ler até N bytes do corpo (custo sem ganho, pois nada é validado no
  corpo); expor a exceção original (vaza detalhes internos).

## R6. Estado, limite de falhas e concorrência de gravação

- **Decision**: `EndpointHealth.RecordResult(outcome, now, threshold)` no domínio: sucesso →
  `ConsecutiveFailures = 0`, estado `Online` (registra `LastStateChangedAtUtc` se mudou); falha →
  `ConsecutiveFailures++` e, se `>= threshold`, `Offline` (registra mudança). Antes do primeiro
  resultado o estado é `Waiting`. "Pausado" não é armazenado: o DTO usa `Paused` quando
  `Endpoint.IsActive == false`. Reativar chama `EndpointHealth.Reset(now)` (zera contagem, `Waiting`,
  limpa `LastScheduledStartedAtUtc` para a primeira verificação em ≤ 30 s). `RunCheckHandler` grava a
  verificação e o estado numa transação, com `SELECT … FOR UPDATE` na linha de saúde.
- **Rationale**: a trava de reivindicação já impede duas execuções simultâneas do mesmo endpoint; o
  `FOR UPDATE` garante consistência mesmo se uma trava expirada permitir uma sobreposição rara
  (FR-013). O limite vem de `MonitoringOptions` lido a cada resultado, então mudá-lo vale na próxima
  verificação (caso de borda da spec).
- **Alternatives considered**: derivar o estado das últimas N linhas a cada leitura (caro na
  listagem); armazenar "Pausado" (duplica informação de `IsActive` e cria divergência).

## R7. Persistência, índices e retenção

- **Decision**: `check_results` (append-only) com índice composto
  `(EndpointId, StartedAtUtc DESC)` e `(EndpointId, IsSuccess, StartedAtUtc DESC)`; índice por
  `StartedAtUtc` para a limpeza. `endpoint_health` com PK `EndpointId`. A limpeza apaga em lotes de
  10.000 (`DELETE … WHERE ctid IN (SELECT ctid … LIMIT 10000)`) até não restar linhas expiradas, uma
  vez ao dia (cron) e também logo após o boot; nunca altera `endpoint_health`.
- **Rationale**: atende SC-006 (100 mil verificações por endpoint em < 1 s) com varredura de índice;
  lotes evitam transações longas e bloat. Estimativa de volume: 1.000 endpoints a 300 s ≈ 8,6 M
  linhas em 30 dias (aceitável sem particionamento); no pior caso (30 s) ≈ 86 M, o que será
  reavaliado por uma spec de escala/agregações antes de aumentar a retenção.
- **Alternatives considered**: particionamento por mês (complexidade de migração e de limpeza sem
  necessidade no MVP); TimescaleDB (extensão fora da stack).

## R8. Histórico e resumo

- **Decision**: `GET /api/v1/endpoints/{id}/checks` com filtros `from`, `to` (UTC), `result`
  (`success|failure`), `statusCode`, `page`, `pageSize` (20/100). O resumo (total, sucessos, taxa de
  sucesso, tempo médio de resposta das verificações com resposta) vem de **uma** consulta agregada
  sobre o mesmo filtro, na mesma resposta. Validação: `from <= to`, janela dentro da retenção,
  `statusCode` 100–599, `result` conhecido; endpoint resolvido primeiro por tenant (404 genérico).
- **Rationale**: um round trip atende a lista e os números exibidos; respeita FR-016/FR-017.
- **Alternatives considered**: endpoint separado para o resumo (duplica filtros e permite
  divergência entre lista e resumo).

## R9. Pedido manual ("Verificar agora")

- **Decision**: `POST /api/v1/endpoints/{id}/checks` responde `202 Accepted`. `RunManualCheckHandler`
  valida tenant/ativo, tenta reivindicar a trava do endpoint com a mesma operação atômica do
  despachante (sem alterar `LastScheduledStartedAtUtc`) e enfileira com `Origin = Manual`; trava já
  vigente → `409 check_in_progress`; endpoint pausado → `409 endpoint_paused`; outro tenant, excluído
  ou inexistente → 404 genérico. Limite por usuário por uma política `manual-check` do rate limiter
  do framework (10/min por `sub`), com `429` + `Retry-After` (mesmo ProblemDetails `rate_limited` da
  002).
- **Rationale**: reaproveita a trava (nunca duas simultâneas, FR-007) e não desloca o ritmo
  automático (FR-026). A resposta assíncrona evita segurar uma requisição por até 120 s; a interface
  mostra o resultado por polling.
- **Alternatives considered**: execução síncrona na requisição (bloqueia e estoura timeouts de
  proxy); registrar o pedido e deixar o despachante executar (atrasa até 5 s e complica a ordem).

## R10. Configuração por ambiente (seção `Monitoring`)

- **Decision**: `Enabled` (padrão `true`; `false` nos testes que chamam o despachante diretamente),
  `FailureThreshold=3` (1–10), `RetentionDays=30`, `MaxConcurrency=20`, `DispatchIntervalSeconds=5`,
  `LeaseGraceSeconds=30`, `ManualChecksPerMinute=10`, `MaxResponseHeadersKilobytes=16`,
  `AllowPrivateDestinations=false`, `UserAgent="UptimeX/1.0 (+monitoring)"`. Valores inválidos falham
  o startup com mensagem clara.
- **Rationale**: FR-025; padrões seguros; nenhum segredo envolvido.

## R11. Frontend

- **Decision**: lista: `EndpointStatusBadge` (Online/Offline/Aguardando/Pausado) com "última
  verificação há X" e filtro `state` em `EndpointFilters`; detalhes: `EndpointHealthCard`,
  `CheckHistory` (tabela paginada, filtros de período/resultado/código, resumo) e `RunCheckButton`.
  Atualização por `refetchInterval` (15 s na lista e nos detalhes; 3 s por até 30 s depois de "Verificar
  agora"), pausado quando a aba está oculta (`refetchIntervalInBackground=false`). Horários exibidos no
  fuso do navegador (`Intl.DateTimeFormat`); filtros enviados em UTC.
- **Rationale**: entrega a experiência sem SignalR (que pertence ao dashboard) e reaproveita o padrão
  TanStack Query/MSW/CSS Modules da 001/002.
- **Alternatives considered**: SignalR agora (fora do escopo e da fronteira desta spec); `setInterval`
  manual (perde cache e cancelamento do TanStack Query).

## R12. Observabilidade e higiene de logs

- **Decision**: eventos Serilog estruturados via `ILogger<T>`: `CheckCompleted` (endpoint id, origem,
  resultado, categoria, duração; sem URL), `EndpointStateChanged` (endpoint id, estado anterior e novo),
  `DestinationBlocked` (endpoint id; sem IP resolvido nem URL), `CheckInternalError` (tipo da exceção),
  `ChecksPurged` (quantidade). Nunca URL com credenciais/query, cabeçalhos, corpo ou segredos; o id de
  correlação vem do escopo de log do framework (`TraceId`) e, nos jobs, de um escopo com id por
  execução.
- **Rationale**: FR-024/SC-009, verificado por teste de higiene de logs semelhante ao da 002.

## R13. Estratégia de testes

- **Decision**: (a) Domain: `EndpointHealth` (limite, recuperação, reset), `Endpoint.Evaluate`,
  `DestinationGuard` (tabela de IPs, IPv4-mapped); (b) Application: `RunCheckHandler` com
  `IEndpointProbe` falso, `ListChecks`, manual (conflitos), `CheckDispatcher` com repositório em
  memória; (c) Integração: Postgres real; `Monitoring:Enabled=false` e chamadas diretas a
  `CheckDispatcher.DispatchAsync`/worker com `MutableTimeProvider`; destinos em Kestrel local com
  `AllowPrivateDestinations=true`; duas fábricas contra o mesmo banco para provar execução única;
  testes de bloqueio com a proteção ligada contra um listener real que **não** deve receber conexão
  (loopback, `169.254.169.254` simulado por IP literal, IPv6, nome que resolve para loopback);
  isolamento entre tenants; higiene de logs; contrato OpenAPI; (d) Frontend: MSW para estado, filtros,
  histórico e botão.
- **Rationale**: prova cada requisito sem esperar intervalos reais (mínimo 30 s) e sem flakiness.
