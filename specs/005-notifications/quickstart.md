# Quickstart: Notificações de Incidentes por WhatsApp

Guia de validação ponta a ponta da feature 005. Contratos em [contracts/openapi.yaml](./contracts/openapi.yaml);
modelo em [data-model.md](./data-model.md).

## Pré-requisitos

- .NET 10 SDK, Node.js 22 e Docker (Testcontainers com PostgreSQL **e RabbitMQ**, e a pilha completa).
- Pilhas da 003 e 004 funcionando.
- Para envio real: perfil `whatsapp` do Compose (Evolution API) com `EVOLUTION_API_KEY`, instância
  pareada e `EVOLUTION_ENABLED=true`; sem isso, os avisos ficam `NotSent` (`provider_disabled`).
- `docker compose --profile full up -d --build` sobe também o serviço `rabbitmq`.

## 1. Testes automatizados

```bash
dotnet build UptimeX.sln
dotnet test tests/UptimeX.Domain.Tests
dotnet test tests/UptimeX.Application.Tests
dotnet test tests/UptimeX.Api.IntegrationTests
cd frontend && npm test -- --run && npx tsc --noEmit && npm run build
```

Os testes de integração usam RabbitMQ real em container e um remetente de WhatsApp falso que
simula sucesso, falha temporária e rejeição. Esperado: tudo verde.

## 2. Cenários manuais (API)

Use dois usuários da mesma organização (A e B) e um da outra (C), um endpoint com intervalo de 30 s e
um destino que você consiga ligar e desligar.

1. **Abertura (US1)**: derrube o destino; após o incidente abrir, A e B recebem uma mensagem de
   abertura (nome, início, motivo); C não recebe. `GET /incidents/{id}/notifications` lista
   `Open/Sent` para A e B.
2. **Sem repetição**: mais verificações falhando não geram novos avisos.
3. **Resolução (US2)**: religue o destino; A e B recebem uma mensagem de resolução com a duração.
   Em outro incidente, resolva manualmente com descrição: a mensagem cita quem resolveu e que há
   descrição, sem o texto.
4. **Sem aviso por ação deliberada**: desative/reative ou exclua o endpoint com incidente aberto: nenhum
   aviso de resolução.
5. **Preferências (US3)**: `PUT /notifications/preferences { "incidentAlertsEnabled": false }` para B,
   e `PUT /notifications/preferences/muted-endpoints/{id}` para A; derrube os endpoints e confira
   quem recebe. Endpoint de outra organização → 404.
6. **Falha temporária (US4)**: pare o Evolution durante a queda e religue em < 15 min: o aviso chega
   uma vez, com `attempts > 1`. Mantenha parado por mais de 15 min: `Failed`
   (`retry_window_expired`).
7. **Reinício e duas instâncias**: reinicie a API (ou rode duas) com avisos pendentes: nenhum
   usuário recebe duas mensagens do mesmo tipo.
8. **Sem impacto no monitoramento**: com o Evolution e o RabbitMQ parados, as verificações e os
   incidentes continuam sendo registrados.
9. **Isolamento (US5)**: com o token de C, `GET /incidents/{id}/notifications` de um incidente de A →
   404 idêntico ao de um id inexistente.

## 3. Cenários manuais (interface, `http://localhost:5173`)

1. Página "Notificações": chave de avisos e lista de endpoints com "Silenciar/Reativar"; alterar
   leva até 3 interações.
2. Detalhes do endpoint: botão "Silenciar avisos deste endpoint".
3. Lista de incidentes: botão "Avisos enviados" abre o histórico (tipo, destinatário, horário,
   situação, motivo), sem número de telefone.

## 4. Desempenho e logs

- Teste de carga: 1.000 destinatários em um incidente processados em ≤ 5 min com o remetente falso
  (SC-008).
- Teste de higiene de logs: nenhuma ocorrência de número, URL, token ou texto de descrição (SC-007).

## 5. Encerrar

```bash
docker compose --profile full down
```

## Resultados da validação

Validado em 2026-12-22/23 contra `docker compose --profile full up -d --build`:

- Migração `AddNotifications` aplicada; consumidor RabbitMQ iniciou (a primeira tentativa de conexão falhou enquanto o broker subia e se recuperou sozinha).
- Endpoint inalcançável → incidente aberto após 3 falhas → aviso planejado (`NotificationPlanned`), publicado no RabbitMQ e consumido; sem Evolution configurada o aviso terminou `NotSent` com `provider_disabled`, visível em `GET /api/v1/incidents/{id}/notifications` (sem número de telefone).
- Entrega real por WhatsApp **não** validada (depende do T066 da spec 002 / instância Evolution).
- Testes automatizados: Domain 133, Application 216, Integration 214 (1 ignorado), frontend 124; `tsc` e `vite build` sem erros.
