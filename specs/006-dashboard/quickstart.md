# Quickstart: validar o dashboard

## Preparação
1. `docker compose --profile full up -d --build` (com `MONITORING_ALLOW_PRIVATE=true` para alvos locais).
2. Abrir `http://localhost:5173`, criar uma conta e cadastrar endpoints.

## Testes automatizados
- `dotnet test UptimeX.sln`
- `cd frontend && npm test && npm run build`

## Cenários
| # | Ação | Esperado |
|---|---|---|
| D1 | Entrar no sistema | Dashboard é a página inicial |
| D2 | Organização sem endpoints | Estado vazio com convite para cadastrar |
| D3 | Endpoints saudável, quebrado, novo e desativado | Contagens por estado somam o total |
| D4 | Alternar 24 h, 7 e 30 dias | Disponibilidade e tempo médio iguais ao cálculo de referência |
| D5 | Derrubar um alvo com o painel aberto | Offline e incidente aparecem sem recarregar |
| D6 | Recuperar o alvo | Incidente sai; contagens se atualizam |
| D7 | Parar a API e voltar | Aviso de desatualizado; dados corretos em até 30 s |
| D8 | Duas organizações, um navegador cada | Nada de uma aparece na outra |
| D9 | Sair em uma aba com outra aberta | A outra para de receber avisos em até 5 s |
| D10 | Conferir logs da API e do nginx | Nenhum `access_token` |
| D11 | Duas instâncias da API com Redis (a segunda com `docker compose --profile full run -d --no-deps -p 5081:8080 api`) | Mudança verificada em uma chega a conectado na outra |
| D12 | Larguras 360 px e 1440 px em todas as telas | Menu recolhível, sem rolagem horizontal da página |

Contratos em [contracts/](./contracts/); campos em [data-model.md](./data-model.md).

## Resultados (2026-12-23)

Testes: Domain 133, Application 224, integração 233 (1 ignorado), frontend 141; build do frontend sem erros.

Cenários executados com `docker compose --profile full` e Chrome headless, com
`MONITORING_FAILURE_THRESHOLD=1`:

| # | Resultado |
|---|---|
| D1, D2, D3 | Passaram |
| D4 | Passou: disponibilidade igual à de `/incidents/availability` nos três períodos (o histórico do ambiente tinha minutos; os valores por período são cobertos pelos testes de integração) |
| D5, D6 | Passaram: 36 s após o alvo cair e 24 s após voltar, incluindo o intervalo de verificação de 30 s |
| D7 | Passou: aviso 5 s após parar a API; já removido quando ela voltou a responder |
| D8 | Passou |
| D9 | Passou: conexão da outra aba encerrada em 0,8 s |
| D10 | **Falhou na primeira execução**: o log de erro do nginx gravava a URL com o token quando a API caía. Corrigido (`error_log ... crit` em `/hubs/`) e a falha reproduzida sem vazamento; API sem token nos logs |
| D11 | Passou: 211 ms entre instâncias |
| D12 | Passou: sem rolagem horizontal em 360 px e 1440 px (telas de recuperação de senha e edição não capturadas) |

Desempenho (SC-002): 100 endpoints e 1.000.000 de verificações, período de 30 dias: primeira consulta
~550 ms, seguintes ~60 ms.
