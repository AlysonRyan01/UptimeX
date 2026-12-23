# Research: Notificações de Incidentes por WhatsApp

## R1. Transporte: RabbitMQ com outbox em PostgreSQL

- **Decision**: a decisão de avisar é gravada em `notifications` (uma linha por destinatário) na
  mesma transação do incidente. Um job Quartz (`PublishNotificationsJob`, ~2 s,
  `DisallowConcurrentExecution`) seleciona linhas `Pending` elegíveis com
  `FOR UPDATE SKIP LOCKED`, publica `{ notificationId }` na fila durável `uptimex.notifications`
  com *publisher confirms* e marca `published_at_utc`. Um `BackgroundService` consome com
  `prefetch` pequeno e confirma (ack) só depois de gravar o resultado.
- **Rationale**: a constituição (IV) exige RabbitMQ; o outbox evita o "dual write" (incidente
  gravado sem aviso ou aviso sem incidente) e dá idempotência e histórico com uma única tabela.
- **Alternatives considered**: `Channel<T>` em processo (perde no reinício, não serve a várias
  instâncias); publicar direto do handler (dual write e acoplamento da verificação ao broker);
  MassTransit/outbox de biblioteca (dependência pesada, contra a constituição VII).

## R2. Idempotência e duplicatas

- **Decision**: índice único `(incident_id, user_id, kind)`; o `Status` é token de concorrência;
  o consumidor ignora mensagens cuja linha não está `Pending`. Republicação: linhas `Pending` com
  `published_at_utc` nulo e `next_attempt_at_utc <= now`, ou publicadas há mais de 5 minutos sem
  resultado (mensagem perdida pelo broker).
- **Rationale**: duplicatas de mensagem no broker são inofensivas (segunda leitura vê `Sent`);
  duas instâncias não publicam a mesma linha (`SKIP LOCKED`); a verificação que tentar planejar de
  novo viola o índice e é descartada pelo tratamento já existente na 003.
- **Residual**: queda do processo entre o envio ao WhatsApp e a gravação do `Sent` reenvia na
  reentrega. É a semântica *at-least-once* do broker; janela de milissegundos, documentada e fora
  do que os testes de reinício exercitam (que derrubam antes do envio).

## R3. Elegibilidade de destinatários

- **Decision**: no planejamento, destinatários = usuários da organização com
  `incident_alerts_enabled` (ausência de linha = ligado) e sem o endpoint em
  `notification_muted_endpoints`. Consulta única no repositório; sem N+1.
- **Rationale**: clarificação 1 (todos por padrão, com opt-out). Preferências futuras não alteram
  linhas já planejadas (FR-009).
- **Alternatives considered**: avaliar preferências só no envio (mensagem planejada some se o
  usuário mudar de ideia, mas quebra FR-009 e o histórico).

## R4. Resolução depende da abertura enviada

- **Decision**: ao encerrar por recuperação ou resolução manual, o planner cria a linha
  `Resolution` apenas para usuários cuja linha `Open` está `Sent`. Se a `Open` ainda está
  `Pending`, o consumidor, ao processá-la, vê o incidente encerrado e a marca `NotSent`
  (`incident_closed_before_send`) sem enviar (FR-007). Para a janela em que o consumidor já
  checou "aberto" e o incidente fecha logo depois, após gravar `Sent` ele relê o incidente e, se
  estiver encerrado por recuperação/resolução manual, planeja a `Resolution` naquele momento.
- **Rationale**: clarificação 3 (sem resolução para abertura falha) e FR-007; evita "caiu" sem
  "voltou".
- **Alternatives considered**: sempre planejar a resolução e decidir no envio (cria linhas inúteis
  e mistura estados no histórico).

## R5. Tentativas e janela de 15 minutos

- **Decision**: falha temporária (rede, 5xx, timeout) → `attempts++`, `next_attempt_at_utc =
  agora + min(30 s × 2^(n−1), 5 min)`, `published_at_utc = null` (o job republica quando vencer).
  Se `agora ≥ created_at_utc + 15 min` → `Failed` (`retry_window_expired`). Rejeição definitiva do
  provedor (4xx, número inválido) → `Failed` imediato (`rejected_by_provider`). Envio desativado
  (`Evolution:Enabled=false`) → `NotSent` (`provider_disabled`).
- **Rationale**: clarificação 2; o banco já guarda o relógio, então não são necessários exchanges
  de atraso nem DLX do RabbitMQ.
- **Alternatives considered**: DLX com TTL por tentativa (mais topologia a manter); retentativa em
  laço dentro do consumidor (segura a mensagem e o canal).

## R6. Texto das mensagens

- **Decision**: `MessageBuilder` gera texto simples: abertura = nome do endpoint, início
  (America/Sao_Paulo, `dd/MM/yyyy HH:mm`) e motivo (já truncado a 200 pela 004); resolução =
  nome, duração e, se manual, nome de quem resolveu e a frase "há uma descrição no incidente"
  (clarificação 4); nunca URL, descrição, token ou número. Nome do endpoint truncado a 80
  caracteres, mensagem total a 600; quebras de linha do conteúdo variável trocadas por espaço.
- **Rationale**: FR-002/005/015/016; o texto é montado no envio a partir do banco (não é guardado).
- **Alternatives considered**: guardar o texto na linha (cresce o banco e retém dados livres).

## R7. Remetente e ambiente

- **Decision**: `IWhatsAppSender` (Application) com `EvolutionWhatsAppSender` (Infrastructure)
  reutilizando `EvolutionApiClient`; resultado tipado (`Sent`, `Transient`, `Rejected`) em vez de
  exceções de fluxo. Em testes, remetente falso injetado. Fora de Development, `Evolution:Enabled`
  e `RabbitMq:*` são obrigatórios (mesma regra da 002); em Development sem RabbitMQ configurado, o
  consumidor e o job ficam desativados e as linhas permanecem `Pending`/`NotSent` sem erro.
- **Rationale**: FR-019; troca fácil do canal no futuro sem mexer no domínio.

## R8. Consultas e API

- **Decision**: `GET /api/v1/notifications/preferences`; `PUT /api/v1/notifications/preferences`
  (`{ incidentAlertsEnabled }`); `PUT` e `DELETE /api/v1/notifications/preferences/muted-endpoints/{endpointId}`
  (idempotentes, 204; endpoint de outra organização ou inexistente → 404);
  `GET /api/v1/incidents/{id}/notifications` (404 para incidente alheio). A lista mostra nome do
  destinatário, tipo, situação, horários, tentativas e código do motivo; **nunca** o número.
- **Rationale**: FR-008/010/013/014/015; rotas pequenas e sem corpo desnecessário.

## R9. Frontend

- **Decision**: feature `notifications` com página `/notifications` (nav "Notificações"): chave
  "Receber avisos de incidentes" e lista de endpoints com "Silenciar/Reativar avisos"; botão
  "Silenciar avisos" nos detalhes do endpoint; botão "Avisos enviados" em `IncidentActions` que abre
  um modal com a lista (situação, destinatário, horário, motivo). TanStack Query com atualização
  por polling de 15 s; React Hook Form não é necessário (controles simples), Zod só no corpo da
  preferência.
- **Rationale**: SC-006 (≤ 3 interações); reaproveita os padrões de modal e lista da 004.

## R10. Observabilidade e privacidade

- **Decision**: eventos `NotificationPlanned` (contagem), `NotificationSent`, `NotificationFailed`,
  `NotificationNotSent`, `NotificationRetry`, `NotificationPublished`, com `notificationId`,
  `incidentId`, `kind`, `status`, `attempt` e código do motivo; nunca número, nome do endpoint,
  texto, URL, descrição ou chave da Evolution. Teste de higiene de logs como na 003/004.
- **Rationale**: FR-015, SC-007.
