# UptimeX

SaaS de monitoramento de disponibilidade de APIs (ASP.NET Core / .NET 10, PostgreSQL, React).

## Monitoramento periódico (feature 003)

Endpoints ativos são verificados automaticamente no intervalo configurado. A seção `Monitoring`
(variáveis `Monitoring__*`) define parâmetros de plataforma; não são campos do endpoint.

| Chave | Padrão | Faixa | Descrição |
| --- | --- | --- | --- |
| `Enabled` | `true` | — | Liga o despachante (Quartz) e os workers |
| `FailureThreshold` | `3` | 1–10 | Falhas consecutivas para um endpoint ficar Offline (global) |
| `RetentionDays` | `30` | 1–365 | Retenção do histórico de verificações |
| `MaxConcurrency` | `20` | 1–200 | Verificações simultâneas por instância |
| `DispatchIntervalSeconds` | `5` | 1–60 | Cadência do despachante |
| `LeaseGraceSeconds` | `30` | 5–300 | Folga da trava de execução além do timeout |
| `ManualChecksPerMinute` | `10` | 1–120 | Limite de "Verificar agora" por usuário |
| `AllowPrivateDestinations` | `false` | — | Permite destinos internos; **somente** Development/Testing (falha o startup caso contrário) |

Destinos internos (loopback, redes privadas, link-local/metadados de nuvem, IPv6 local) são sempre
bloqueados na conexão, a menos que `AllowPrivateDestinations=true` em desenvolvimento. No
`docker-compose.yml` use `MONITORING_ALLOW_PRIVATE=true` para monitorar serviços locais.

Detalhes: `specs/003-periodic-monitoring/` (spec, plano, contrato e quickstart).

## Incidentes (feature 004)

Um incidente é um período de indisponibilidade de um endpoint.

- **Abertura**: quando o endpoint passa a Offline (3 falhas consecutivas). O início é a primeira falha
  da sequência. Há no máximo um incidente aberto por endpoint.
- **Encerramento**: `ResolvedAutomatically` (voltou a Online), `ResolvedManually` (descrição
  obrigatória de 1 a 1000 caracteres), `ClosedByReactivation` (endpoint desativado e reativado) e
  `ClosedByDeletion` (endpoint excluído). Resolver manualmente não muda o estado do endpoint nem abre
  outro incidente enquanto ele seguir Offline.
- **Pausa**: desativar um endpoint com incidente aberto mantém o incidente aberto (`monitoringPaused`);
  o tempo pausado não conta na disponibilidade.
- **Disponibilidade**: `100 × (1 − indisponível / monitorado)` no período (padrão 24 h, máximo 366
  dias), arredondada a 2 casas; `null` ("Sem dados") quando não há tempo monitorado. Na organização é a
  média simples dos endpoints não excluídos. Calculada sob demanda, sem agregados armazenados.
- Incidentes são mantidos indefinidamente.

Rotas: `GET /api/v1/incidents`, `/incidents/availability`, `/incidents/{id}`,
`POST /incidents/{id}/resolution`, `PUT /incidents/{id}/description`,
`GET /endpoints/{id}/incidents` e `/endpoints/{id}/availability`.

Detalhes: `specs/004-incidents/` (spec, plano, contrato e quickstart).

## Notificações por WhatsApp (feature 005)

Quando um incidente abre ou é resolvido, os usuários da organização recebem um aviso por WhatsApp.

- **Quem recebe**: todos os usuários da organização, por padrão. Cada usuário pode desligar os
  próprios avisos e silenciar endpoints específicos (página "Notificações" ou botão no endpoint).
- **Abertura**: um aviso por usuário elegível, sem repetição enquanto o incidente seguir aberto.
- **Resolução**: só para quem recebeu a abertura, e só em `ResolvedAutomatically` e
  `ResolvedManually` (a mensagem cita quem resolveu e que há descrição, nunca o texto dela).
  Reativar ou excluir o endpoint não gera aviso.
- **Entrega**: o aviso é gravado na mesma transação do incidente (tabela `notifications`, que também é
  o histórico), um job Quartz o publica no RabbitMQ e um consumidor envia pela Evolution API. Falha
  temporária → novas tentativas com espera crescente por até **15 minutos**; depois, `Failed`.
  Estados: `Pending`, `Sent`, `Failed`, `NotSent`. Falhas de envio nunca afetam verificações nem
  incidentes. A entrega é *at-least-once*: uma queda do processo entre o envio e a gravação do
  resultado pode repetir uma mensagem (janela de milissegundos).
- **Privacidade**: as mensagens não trazem a URL do endpoint; logs e histórico não trazem número,
  texto ou descrição.

Configuração (variáveis de ambiente): `Notifications__Enabled` (obrigatório fora de Development),
`RabbitMq__Host`, `RabbitMq__Port`, `RabbitMq__User`, `RabbitMq__Password`, `Evolution__*` (feature
002). O `docker compose --profile full up` já sobe o serviço `rabbitmq` (painel em
`http://localhost:15672`; defina `RABBITMQ_PASSWORD` fora de desenvolvimento). Sem a Evolution API
configurada, os avisos terminam como `NotSent` (`provider_disabled`).

> Antes de liberar a feature, valide a entrega real por WhatsApp (tarefa T066 da spec 002).

Rotas: `GET`/`PUT /api/v1/notifications/preferences`,
`PUT`/`DELETE /api/v1/notifications/preferences/muted-endpoints/{endpointId}` e
`GET /api/v1/incidents/{id}/notifications`.

Detalhes: `specs/005-notifications/` (spec, plano, contrato e quickstart).
