# Research: Incidentes de Indisponibilidade

Decisões técnicas que resolvem o desenho da feature 004. Não restaram itens
`NEEDS CLARIFICATION`. As decisões de produto já estão em `spec.md` (seção Clarifications).

## R1. Onde detectar a transição: no próprio `RunCheckHandler`, na mesma transação

- **Decision**: o `RunCheckHandler` já guarda `previousState` e compara com `health.State` depois
  de `RecordResult`. A mesma comparação decide o incidente: `previous != Offline && atual ==
  Offline` abre; `previous == Offline && atual == Online` encerra como "resolvido
  automaticamente". O incidente é adicionado/alterado no mesmo `DbContext` e confirmado pelo mesmo
  `SaveChangesAsync` que grava a verificação e o estado. Nada de evento, fila ou job extra.
- **Rationale**: uma única transação torna impossível o estado "Offline sem incidente" por falha
  parcial (FR-007, SC-003) e elimina o atraso (FR-024 pede segundos, e aqui é zero). A constituição
  proíbe eventos de domínio e pipelines; a chamada direta é o caminho mais simples. A transição
  Waiting → Offline (3 falhas desde o início) também abre incidente, porque `previous` não é
  Offline.
- **Alternatives considered**: (a) job periódico que reconcilia incidentes com `endpoint_health`:
  atraso, mais um job e janela de inconsistência; (b) gatilho no banco: lógica de negócio fora do
  Domain, viola o Princípio I; (c) evento de domínio: proibido pela constituição.

## R2. Início do incidente: primeira falha da sequência

- **Decision**: nova coluna `endpoint_health.failure_streak_started_at_utc`. `RecordResult` grava
  `result.StartedAtUtc` quando uma falha leva `ConsecutiveFailures` de 0 para 1 e limpa a coluna
  em sucesso e em `Reset`. Ao abrir o incidente, `StartedAtUtc = health.FailureStreakStartedAtUtc ??
  result.StartedAtUtc` (o fallback cobre linhas antigas sem a coluna). O motivo
  (`FailureMessage`) é o da falha que confirmou o Offline, como na spec.
- **Rationale**: mantém o início exato sem varrer `check_results`, que é apagado em 30 dias e
  poderia ser consultado a cada transição.
- **Alternatives considered**: consultar a primeira falha em `check_results`: query extra por
  transição e dependência da retenção; usar o horário da transição para Offline: contradiz a
  clarificação.

## R3. Unicidade e corrida: índice único parcial e token de concorrência

- **Decision**: índice único parcial `UX_incidents_open_endpoint` em `incidents(endpoint_id)
  WHERE status = 'Open'` garante no máximo um aberto por endpoint (FR-003) como última linha de
  defesa, já que a trava (lease) da 003 serializa as verificações do mesmo endpoint. A coluna
  `status` é token de concorrência do EF (mesma técnica de `RefreshToken.UsedAtUtc`): dois
  encerramentos simultâneos do mesmo incidente fazem o segundo falhar com
  `ConcurrencyConflictException`.
  - `ResolveIncidentHandler` e `UpdateIncidentDescriptionHandler` capturam a exceção e devolvem
    `Conflict` com `code = incident_already_closed` (resolução) ou repetem a leitura (descrição
    não muda a situação, então não precisa de conflito).
  - `RunCheckHandler`: se a recuperação automática perder a corrida contra uma resolução manual,
    a transação inteira é revertida. O handler captura `ConcurrencyConflictException` e
    `UniqueConstraintViolationException`, registra `CheckDiscardedConflict` e retorna sem gravar
    nada; a trava expira (≤ timeout + folga) e o endpoint é verificado de novo, já com o incidente
    encerrado. A janela é de milissegundos e exige uma resolução manual coincidindo com a
    recuperação, então a perda de uma verificação é aceitável e autocorrigida.
- **Rationale**: reaproveita exceções e o padrão já existentes na 002, sem transação manual nem
  abstração nova.
- **Alternatives considered**: `SELECT ... FOR UPDATE` do incidente: exige transação explícita
  fora do `IUnitOfWork` simples; `UPDATE ... WHERE status = 'Open'` com linhas afetadas: não
  participa da transação única do fluxo de verificação.

## R4. Pausa, reativação e exclusão

- **Decision**:
  - **Desativar**: nada acontece com o incidente. `monitoringPaused` é derivado em leitura
    (`status = Open` e endpoint inativo). `SetEndpointStatusHandler` registra o início de uma pausa
    em `endpoint_pauses` (`EndpointPause.Start`).
  - **Reativar**: o handler fecha a pausa aberta (`EndpointPause.End`) e, se houver incidente
    aberto, chama `Incident.CloseByReactivation(now)`; `health.Reset(now)` já existente volta o
    estado para Aguardando.
  - **Excluir**: `DeleteEndpointHandler` fecha o incidente aberto com
    `Incident.CloseByDeletion(now)`. O histórico de incidentes é preservado (`incidents` não
    depende do `IsDeleted` do endpoint; a listagem da organização continua mostrando o nome).
  - **Criar endpoint inativo**: `CreateEndpointHandler` registra a pausa desde a criação.
  Tudo na mesma unidade de trabalho da operação.
- **Rationale**: a 003 já deriva "Pausado" de `IsActive`; repetir o dado no incidente criaria
  uma segunda fonte de verdade. A tabela de pausas só existe para descontar o tempo na
  disponibilidade.
- **Alternatives considered**: coluna `is_paused` no incidente, mantida pelos handlers: duplica a
  informação e fica inconsistente se algum caminho esquecer de atualizá-la.

## R5. Cálculo da disponibilidade: SQL de interseção de intervalos

- **Decision**: para um período `[from, to]` (padrão: últimas 24 horas; máximo 366 dias), por
  endpoint:
  - `monitorado` = `[max(from, created_at), min(to, coalesce(deleted_at, now))]` menos a
    interseção com as pausas;
  - `indisponível` = soma das interseções de cada incidente `[started, coalesce(ended, now)]` com
    o período, menos a interseção tripla com as pausas;
  - `disponibilidade = 100 × (1 − indisponível / monitorado)`, ou **nulo ("sem dados")** quando
    `monitorado = 0` (FR-019);
  - `incidentes` = quantos incidentes tiveram interseção com o período.
  A organização é a **média simples** dos percentuais dos endpoints não excluídos com tempo
  monitorado (clarificação), mais a soma de incidentes e de tempo indisponível. Implementado em uma
  consulta SQL com `tstzrange` e `LATERAL`/agregação por endpoint em
  `IncidentRepository.GetAvailabilityAsync`, protegida por `tenant_id`. O percentual é arredondado a
  2 casas e nunca fica abaixo de 0.
- **Rationale**: a fonte de verdade são os incidentes e as pausas; nada precisa ser agregado em
  tabela. Com índices por endpoint e período, 100.000 incidentes ficam abaixo de 1 s (SC-005), o que
  será validado por teste de carga.
- **Alternatives considered**: tabela de buckets pré-agregados: mais uma estrutura para manter
  consistente; calcular em C#: move muitos dados e dificulta a meta de desempenho.

## R6. Consultas e filtros

- **Decision**: `GET /incidents` (organização) e `GET /endpoints/{id}/incidents` compartilham o
  `ListIncidentsHandler`. Filtros: `status` (`open`, `closed` ou ausente = todos), `endpointId`
  (apenas na lista da organização), `from`/`to` (incidentes que **têm interseção** com o período),
  `page` (≥ 1) e `pageSize` (1–100, padrão 20). Ordenação por `started_at_utc` e `id`
  decrescentes. `from > to` ou período maior que 366 dias → validação por campo. O nome do
  endpoint vem de `endpoints` por `JOIN` (sem filtro de exclusão, para preservar o histórico); o nome
  de quem resolveu vem de `users`. A lista de um endpoint inexistente ou excluído → 404.
- **Rationale**: um handler e um repositório servem as duas rotas; índices
  `(tenant_id, started_at_utc DESC)` e `(tenant_id, endpoint_id, started_at_utc DESC)` cobrem as
  ordenações, e o índice parcial de abertos cobre o filtro `status=open`.
- **Alternatives considered**: handlers separados por rota: duplicação sem ganho.

## R7. Descrição e resolução manual

- **Decision**: um único campo `Description` (1–1000 caracteres, texto simples). `POST
  /incidents/{id}/resolution` exige a descrição e encerra como "resolvido manualmente" (autor =
  `ICurrentUser.UserId`, fim = agora). `PUT /incidents/{id}/description` cria ou substitui a
  descrição de qualquer incidente da organização sem tocar em início, fim, duração ou situação. A
  descrição nunca é logada. A API só valida o tamanho; o frontend renderiza como texto (React
  escapa), então não há interpretação de marcação.
- **Rationale**: a spec trata "descrição" e "nota" como o mesmo texto editável; dois campos
  criariam uma distinção sem uso.
- **Alternatives considered**: campos separados `ResolutionDescription` e `Note`: sem ganho para o
  usuário e mais validação.

## R8. Migração e dados existentes

- **Decision**: uma migração `AddIncidents` cria as tabelas e a coluna e executa backfill em SQL:
  (1) `endpoint_pauses` para endpoints não excluídos e inativos, com início em `updated_at_utc`
  (melhor aproximação disponível); (2) `failure_streak_started_at_utc = last_check_started_at_utc`
  para linhas com `consecutive_failures > 0`; (3) um incidente aberto para cada endpoint não
  excluído cujo estado armazenado é Offline, com início em `coalesce(failure_streak_started_at_utc,
  last_state_changed_at_utc, last_check_started_at_utc)` e motivo em `last_failure_message`. Sem
  chaves estrangeiras, como nas tabelas da 003.
- **Rationale**: sem o backfill, endpoints já Offline nunca teriam incidente (a transição já
  ocorreu) e o invariante da FR-007 começaria quebrado.
- **Alternatives considered**: reconciliação em tempo de execução ("se Offline e sem incidente,
  abre"): conflita com a regra de não reabrir após resolução manual (FR-010).

## R9. Logs e observabilidade

- **Decision**: eventos estruturados `IncidentOpened` (incidente, endpoint), `IncidentClosed`
  (incidente, endpoint, situação), `IncidentDescriptionUpdated` e `CheckDiscardedConflict`. Nenhum
  inclui URL, mensagem de falha, descrição, tokens ou segredos; só identificadores e a situação.
  Teste de higiene de logs no mesmo estilo do `MonitoringLogHygieneTests` da 003.
- **Rationale**: FR-023 e SC-008.

## R10. Frontend

- **Decision**: feature `incidents/` com `incidentsApi.ts`, hooks do TanStack Query
  (`refetchInterval` de 15 s nas listas e no incidente em andamento, como na 003), formulário de
  descrição com React Hook Form + Zod (1–1000, mensagens em PT-BR), modal de resolução no padrão do
  `DeleteEndpointModal`, `AvailabilityCard` com seletor de período (24 h, 7 d, 30 d) e estados de
  carregamento, vazio e erro. A página de detalhes do endpoint mostra o incidente em andamento
  (consulta `status=open&pageSize=1`), o histórico e a disponibilidade. Nova rota `/incidents` e
  link na navegação.
- **Rationale**: segue a constituição (TanStack Query, RHF + Zod, CSS Modules, sem biblioteca de
  UI) e reaproveita os padrões da 003.
- **Alternatives considered**: acrescentar `openIncident` ao `EndpointDto`: altera o contrato
  da 001/003 e acopla as features; a consulta extra é barata.
