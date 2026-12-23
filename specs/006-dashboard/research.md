# Research: Dashboard em Tempo Real

## R1. Conteúdo das mensagens em tempo real
- **Decision**: apenas o aviso `dashboardChanged`, sem dados; o cliente refaz `GET /api/v1/dashboard`.
- **Rationale**: uma só fonte de cálculo e de autorização; reconexão e eventos perdidos resolvidos pela mesma consulta.
- **Alternatives**: enviar deltas (duplica regras no navegador, proibido pela stack, e amplia o risco de vazamento).

## R2. Várias instâncias
- **Decision**: backplane Redis do SignalR quando `Redis:ConnectionString` estiver configurado; sem ele, em memória. Fora de Development a ausência gera aviso no startup.
- **Rationale**: solução suportada pelo SignalR; Redis já é a tecnologia da stack para estado efêmero.
- **Alternatives**: fanout no RabbitMQ ou `LISTEN/NOTIFY` do PostgreSQL (exigem código de distribuição próprio).

## R3. Sem sticky sessions
- **Decision**: cliente usa somente WebSockets com `skipNegotiation`.
- **Rationale**: a negociação em duas etapas exigiria afinidade no balanceador. Sem WebSocket, vale o polling (FR-011).

## R4. Autenticação e sessão
- **Decision**: JWT em `access_token` na query, aceito **somente** em `/hubs/*`; mesma validação de sessão da API; `CloseOnAuthenticationExpiration`; o cliente para a conexão no logout; `DashboardConnectionMonitor` verifica a cada 5 s as sessões das conexões locais e aborta as revogadas ou expiradas.
- **Rationale**: navegadores não enviam cabeçalho Authorization em WebSocket. Antes de (re)conectar, o cliente renova o token se faltarem menos de 30 s para vencer (`getFreshAuthToken`): com a tolerância de relógio do servidor, um token quase vencido causaria um ciclo de conexão e encerramento.
- **Alternatives**: cookie de autenticação (novo mecanismo, exige proteção CSRF).

## R5. Token em logs (obrigatório)
- **Decision**: em `Program.cs`, `MinimumLevel.Override("Microsoft.AspNetCore", Warning)`; no nginx, `access_log off` em `/hubs/`; teste de higiene de logs cobrindo o token.
- **Rationale**: o Serilog atual não lê a seção `Logging` do appsettings, então os logs de requisição em `Information` incluiriam a query com o token.

## R6. Detectar mudanças
- **Decision**: chamada explícita a `IDashboardNotifier.Changed(tenantId)` após `SaveChangesAsync` em: verificação (`RunCheckHandler`), criar, editar, ativar/desativar e excluir endpoint, e resolver incidente.
- **Rationale**: a constituição proíbe eventos de domínio e decorators.
- **Alternatives**: interceptor do EF Core (comportamento implícito).

## R7. Rajadas
- **Decision**: o adaptador envia o primeiro aviso na hora e no máximo um a cada 2 s por organização (o último nunca é perdido). O cliente não cancela uma consulta em andamento; agenda só mais uma.
- **Rationale**: limita consultas repetidas e cabe nos 5 s de SC-003.

## R8. Cálculos
- **Decision**: disponibilidade reutiliza `IIncidentRepository.GetAvailabilityAsync`, movendo a média da organização para `AvailabilityMath` (compartilhada com o handler da 004). Incidentes ativos reutilizam `ListAsync(IsOpen: true, page 1, 10)`. Contagens usam a mesma regra de estado de `EndpointDto` (inativo = Pausado; sem linha = Aguardando). Excluídos saem pelo filtro global.
- **Rationale**: FR-009, mesmos números nas telas.

## R9. Desempenho do tempo médio e das últimas verificações
- **Decision**: índice `(tenant_id, started_at_utc DESC) INCLUDE (endpoint_id, response_time_ms)`; agregação direta no banco.
- **Risk**: média de 30 dias sobre 1.000.000 de linhas é o ponto mais pesado; o teste de SC-002 decide. Se falhar, a alternativa é uma tabela de agregados, que exige revisar este plano.
- **Migração**: criar o índice bloqueia escritas na tabela; aplicar em janela de baixa carga em bases grandes.

## R10. Frontend em tempo real
- **Decision**: `useDashboardLive` invalida a consulta a cada aviso e ao reconectar; reconexão própria (o encerramento pelo servidor não dispara a automática), sem limite e com espera máxima de 10 s; a consulta em andamento nunca é cancelada (`cancelRefetch: false`) e é repetida uma vez se houve aviso durante ela; o aviso de desatualizado só aparece após 5 s sem conexão; polling de 15 s desconectado e de 60 s conectado (durações e janelas avançam sem eventos). Em DevAuth, só polling.

## R11. Visual
- **Decision**: recriar o Horizon UI com tokens e CSS Modules; DM Sans servida localmente com `OFL.txt`; ícones em SVG próprios.
- **Alternatives**: Tailwind ou Chakra (proibidos pela constituição).
