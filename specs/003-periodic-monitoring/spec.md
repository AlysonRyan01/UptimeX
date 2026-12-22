# Feature Specification: Monitoramento Periódico de Endpoints

**Feature Branch**: `003-periodic-monitoring`

**Created**: 2026-12-22

**Status**: Draft

**Input**: User description: "003-periodic-monitoring — monitoramento periódico dos endpoints: executar automaticamente as verificações HTTP dos endpoints ativos no intervalo configurado, respeitando timeout e códigos esperados, registrar cada resultado, manter o estado atual do endpoint (saudável, offline ou desconhecido) com limite de falhas consecutivas, expor histórico filtrável e estado na API e na interface, com isolamento por organização e proteção contra uso do monitoramento para acessar redes internas. Fora do escopo: incidentes, notificações e dashboard."

## Clarifications

### Session 2026-12-22

- Q: O limite de falhas consecutivas para um endpoint ficar Offline deve ser igual para todos os endpoints ou configurável em cada endpoint? → A: Global para todos os endpoints (padrão 3, entre 1 e 10, configurado por ambiente); o cadastro de endpoints da feature 001 não muda.
- Q: Por quanto tempo o histórico de verificações deve ser guardado antes de ser apagado automaticamente? → A: 30 dias (padrão, configurável por ambiente); verificações mais antigas são removidas automaticamente.
- Q: O usuário deve poder disparar uma verificação imediata de um endpoint (botão "Verificar agora"), além das verificações automáticas? → A: Sim: botão "Verificar agora" nos detalhes, com limite de uso por usuário e sem duplicar uma verificação em andamento.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Verificar automaticamente os endpoints ativos e registrar o resultado (Priority: P1)

Depois de cadastrar um endpoint ativo, o usuário não precisa fazer mais nada: o sistema acessa a URL
no intervalo configurado, confere se a resposta chegou dentro do timeout e com um dos códigos HTTP
esperados, e registra o resultado de cada verificação (data/hora, código recebido, tempo de resposta,
sucesso ou falha e, quando falhar, o motivo). Endpoints inativos ou excluídos não são verificados.

**Why this priority**: Sem execução automática o produto apenas cadastra URLs; esta história é o
coração do UptimeX e a base de estado, histórico, incidentes e notificações futuros.

**Independent Test**: Pode ser testada cadastrando um endpoint ativo que responde com o código
esperado e outro que responde com código inesperado ou excede o timeout, aguardando o intervalo
configurado e conferindo que cada verificação foi registrada exatamente uma vez com o resultado
correto, sem nenhuma ação do usuário.

**Acceptance Scenarios**:

1. **Given** um endpoint ativo com intervalo de 60 segundos, **When** passam 3 intervalos, **Then**
   existem 3 verificações registradas para ele, cada uma com data/hora distinta, e nenhuma duplicada.
2. **Given** um endpoint cujo destino responde com um código HTTP esperado dentro do timeout,
   **When** a verificação é executada, **Then** o resultado é registrado como sucesso com o código e
   o tempo de resposta medido.
3. **Given** um endpoint cujo destino responde com um código HTTP fora da lista esperada, **When** a
   verificação é executada, **Then** o resultado é registrado como falha, com o código recebido e o
   motivo "código inesperado".
4. **Given** um endpoint cujo destino não responde dentro do timeout configurado, está
   inacessível, falha na resolução de nome ou apresenta erro de conexão ou de certificado,
   **When** a verificação é executada, **Then** o resultado é registrado como falha com um motivo
   legível em PT-BR, sem código HTTP, e a verificação termina no máximo no timeout configurado.
5. **Given** um endpoint desativado ou excluído, **When** passa o seu intervalo, **Then** nenhuma
   verificação é executada para ele.
6. **Given** um endpoint recém-criado ativo ou reativado, **When** o usuário o salva, **Then** a
   primeira verificação ocorre em até 30 segundos, sem esperar um intervalo completo.
7. **Given** um endpoint ativo, **When** o usuário aciona "Verificar agora" nos detalhes, **Then** o
   pedido é aceito de imediato, uma verificação extra é executada em seguida, aparece no histórico
   marcada como manual e atualiza estado e falhas consecutivas como qualquer outra; **Given** uma
   verificação do mesmo endpoint já em andamento, **Then** o novo pedido é recusado com mensagem
   clara; **Given** o usuário acima do limite de pedidos manuais, **Then** o pedido é recusado
   informando quando poderá tentar de novo; **Given** um endpoint pausado, **Then** o pedido é
   recusado com mensagem clara.

---

### User Story 2 - Ver o estado atual de cada endpoint (Priority: P1)

O usuário vê, na lista e nos detalhes de cada endpoint, se ele está **Online**, **Offline**,
**Aguardando verificação** (ainda sem resultados) ou **Pausado** (monitoramento desativado), com o
horário e o resultado da última verificação. Um endpoint só passa a Offline depois de um número
configurável de falhas consecutivas (padrão: 3), para não alarmar por falhas transitórias, e volta a
Online na primeira verificação bem-sucedida.

**Why this priority**: O estado é a resposta direta à pergunta do usuário ("minha API está no ar?")
e é o insumo que incidentes, notificações e dashboard consumirão.

**Independent Test**: Pode ser testada com um destino controlável: manter o destino saudável (estado
Online), derrubá-lo e conferir que o estado permanece Online após 1 e 2 falhas, vira Offline na 3ª
falha consecutiva, e volta a Online na primeira verificação bem-sucedida seguinte.

**Acceptance Scenarios**:

1. **Given** um endpoint Online com limite de 3 falhas consecutivas, **When** ocorrem 2 falhas
   seguidas, **Then** o estado continua Online e a lista informa as falhas consecutivas em curso.
2. **Given** o mesmo endpoint com 2 falhas consecutivas, **When** ocorre a 3ª falha seguida, **Then**
   o estado muda para Offline e o horário da mudança fica registrado.
3. **Given** uma sequência de 2 falhas, **When** uma verificação tem sucesso, **Then** a contagem de
   falhas consecutivas volta a zero e o endpoint permanece Online.
4. **Given** um endpoint Offline, **When** uma verificação tem sucesso, **Then** o estado volta
   imediatamente para Online e o horário da recuperação fica registrado.
5. **Given** um endpoint recém-criado sem nenhuma verificação, **When** o usuário o consulta,
   **Then** o estado é "Aguardando verificação"; **Given** um endpoint desativado, **Then** o estado
   é "Pausado" e a última verificação anterior continua visível.
6. **Given** a lista de endpoints, **When** o usuário filtra por estado (Online, Offline, Aguardando,
   Pausado), **Then** somente os endpoints naquele estado são exibidos.

---

### User Story 3 - Consultar o histórico de verificações de um endpoint (Priority: P2)

Nos detalhes de um endpoint, o usuário consulta o histórico de verificações, da mais recente para a
mais antiga, com paginação, e filtra por período, resultado (sucesso/falha) e código HTTP. Cada
linha mostra data/hora, resultado, código, tempo de resposta e motivo da falha. A lista também
exibe um resumo do período filtrado (total de verificações, taxa de sucesso e tempo médio de
resposta).

**Why this priority**: O histórico explica por que o estado mudou e permite diagnosticar problemas
intermitentes; depende das histórias 1 e 2.

**Independent Test**: Pode ser testada com um endpoint que já acumulou verificações de sucesso e
falha: filtrar por período, por falha e por código e conferir que somente as verificações
correspondentes aparecem, na ordem e com a paginação esperadas, e que o resumo bate com os itens.

**Acceptance Scenarios**:

1. **Given** um endpoint com 50 verificações, **When** o usuário abre o histórico, **Then** vê as 20
   mais recentes primeiro, com paginação para as demais.
2. **Given** o histórico, **When** o usuário filtra por resultado "falha" e por um período,
   **Then** só aparecem falhas dentro do período, e o resumo reflete apenas esse conjunto.
3. **Given** o histórico, **When** o usuário filtra por código HTTP 503, **Then** só aparecem
   verificações que receberam 503.
4. **Given** um período sem verificações, **When** o usuário o consulta, **Then** vê uma mensagem
   de vazio explicando que não há verificações no período.
5. **Given** um endpoint excluído, **When** o histórico é pedido, **Then** o sistema responde como
   para um recurso inexistente, e os registros continuam preservados internamente (FR-012 da
   feature 001).

---

### User Story 4 - Monitoramento resiliente e coerente com as mudanças de configuração (Priority: P2)

O usuário pode confiar que o monitoramento continua funcionando mesmo quando algo dá errado: a falha
ou a lentidão de um destino não atrasa nem interrompe as verificações dos demais; se o serviço for
reiniciado, as verificações voltam sozinhas e sem duplicar execuções; e qualquer alteração nos
endpoints (criar, editar intervalo, ativar, desativar, excluir) passa a valer sem intervenção
manual.

**Why this priority**: Garante a confiabilidade prometida pelo produto, mas só tem valor depois de a
verificação básica existir.

**Independent Test**: Pode ser testada com um destino que demora até o timeout junto de destinos
rápidos (os rápidos mantêm seu ritmo), reiniciando o serviço no meio de um intervalo (as
verificações retomam sem duplicar) e alterando o intervalo de um endpoint em execução (o novo ritmo
vale a partir da alteração).

**Acceptance Scenarios**:

1. **Given** um destino lento que sempre estoura o timeout e outros 20 destinos saudáveis, **When**
   passam vários intervalos, **Then** os 20 destinos saudáveis continuam sendo verificados no
   horário previsto.
2. **Given** o serviço de monitoramento reiniciado, **When** ele volta a funcionar, **Then** todos
   os endpoints ativos voltam a ser verificados, uma verificação atrasada pela parada é executada
   logo (sem acumular uma rajada de execuções perdidas) e nenhuma execução é duplicada.
3. **Given** duas instâncias do serviço em execução ao mesmo tempo, **When** um endpoint vence o
   intervalo, **Then** ele é verificado uma única vez.
4. **Given** um endpoint com intervalo de 300 s, **When** o usuário altera para 60 s, **Then** as
   próximas verificações seguem 60 s, sem esperar o ciclo antigo terminar.
5. **Given** um endpoint cuja verificação falha por erro inesperado interno, **When** isso ocorre,
   **Then** o erro é registrado como falha daquela verificação (com motivo genérico) e o
   agendamento dos demais e o do próprio endpoint seguem normalmente.

---

### User Story 5 - Monitorar com segurança, sem expor redes internas nem dados de outros tenants (Priority: P1)

O sistema executa requisições a URLs informadas por usuários, então precisa impedir que o
monitoramento seja usado para alcançar serviços internos do próprio servidor ou da infraestrutura
(rede local, metadados de nuvem, endereços de loopback) e para espionar dados de terceiros. Cada
usuário só enxerga estado e histórico dos endpoints da sua organização.

**Why this priority**: Sem essa proteção a funcionalidade abre uma falha grave de segurança
(requisições do servidor para destinos internos) e viola o isolamento multi-tenant exigido pela
constituição.

**Independent Test**: Pode ser testada cadastrando endpoints cujas URLs apontam para endereços de
loopback, rede privada, link-local e metadados de nuvem (inclusive por nomes que resolvem para
esses endereços) e conferindo que nenhuma requisição é enviada a eles e a falha é registrada;
e, com duas organizações, conferindo que estado e histórico de uma nunca aparecem para a outra.

**Acceptance Scenarios**:

1. **Given** um endpoint cuja URL aponta (diretamente ou depois da resolução de nome) para um
   endereço de loopback, privado, link-local, de metadados de nuvem, multicast ou não
   especificado, **When** a verificação é executada, **Then** nenhuma conexão é aberta, o resultado
   é falha com o motivo "destino não permitido" e o estado evolui como qualquer outra falha.
2. **Given** um destino que redireciona para outro endereço, **When** a verificação é executada,
   **Then** o redirecionamento não é seguido; a resposta de redirecionamento é avaliada como
   qualquer outro código (sucesso apenas se for um código esperado).
3. **Given** um nome de domínio que muda de endereço público para interno entre a validação e a
   conexão, **When** a verificação é executada, **Then** o endereço efetivamente usado na conexão
   também é validado.
4. **Given** duas organizações com endpoints, **When** a organização B consulta estado ou
   histórico do endpoint da A (por id), **Then** recebe a mesma resposta de um recurso inexistente
   (404), e as listas de B nunca incluem verificações ou estados de A.
5. **Given** qualquer verificação, **When** é executada, **Then** o corpo da resposta do destino não
   é armazenado nem exibido, e cabeçalhos de autenticação do usuário nunca são enviados ao destino.

---

### Edge Cases

- **Destino lento só no corpo**: o tempo de resposta mede até o recebimento dos cabeçalhos; o corpo
  não é lido além de um limite pequeno e nunca armazenado.
- **Respostas enormes ou infinitas**: a verificação encerra a leitura e não consome memória ou
  tempo além do limite, mantendo o resultado pelo código recebido.
- **Redirecionamentos**: não são seguidos; `301`/`302` só contam como sucesso se estiverem na lista
  de códigos esperados.
- **Certificado inválido, expirado ou nome não confere em HTTPS**: falha com motivo "certificado
  inválido".
- **Relógio e fuso**: todos os horários são registrados em UTC e exibidos no fuso do navegador.
- **Rajada após indisponibilidade do próprio UptimeX**: execuções vencidas durante a parada não são
  repostas em lote; no máximo uma verificação imediata por endpoint ao voltar.
- **Muitos endpoints no mesmo intervalo**: as execuções são distribuídas no tempo (sem todas no
  mesmo segundo) e a concorrência total é limitada para proteger o servidor.
- **Endpoint editado durante uma verificação em andamento**: a verificação em curso termina com a
  configuração com que começou e o resultado é registrado; a nova configuração vale na próxima.
- **Endpoint excluído durante uma verificação em andamento**: o resultado ainda é registrado no
  histórico preservado, mas nenhuma nova verificação é agendada.
- **Mudança de limite de falhas consecutivas**: o novo limite vale a partir da próxima verificação;
  um endpoint já Offline só volta a Online por sucesso, nunca por mudança de limite.
- **Intervalo menor que o timeout** (ex.: 30 s e 120 s): não se inicia nova verificação do mesmo
  endpoint enquanto a anterior não terminar; nunca há duas verificações simultâneas do mesmo
  endpoint.
- **Pedido manual durante a janela de uma automática**: se a automática já estiver em andamento, o
  pedido manual é recusado por conflito; se a automática vencer durante a manual, ela aguarda o fim
  da manual (nunca há duas simultâneas do mesmo endpoint).
- **Histórico grande**: consultas paginadas e filtradas continuam rápidas com centenas de milhares
  de registros por organização.
- **Retenção**: verificações mais antigas que o período de retenção deixam de aparecer e são
  removidas automaticamente, sem afetar o estado atual.
- **Endpoint reativado após longo período pausado**: a contagem de falhas consecutivas recomeça do
  zero e o estado volta a "Aguardando verificação" até o primeiro resultado.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema MUST executar automaticamente, sem depender de requisições de usuários,
  uma verificação HTTP para cada endpoint ativo no intervalo configurado, usando o método HTTP, a
  URL e o timeout do endpoint, sem corpo de requisição e identificando-se com um User-Agent próprio
  do UptimeX.
- **FR-002**: Uma verificação MUST ser considerada sucesso somente quando o destino responder
  dentro do timeout com um código HTTP presente na lista de códigos esperados do endpoint; qualquer
  outro caso (código inesperado, timeout, falha de conexão, falha de resolução de nome, certificado
  inválido, destino não permitido) MUST ser falha.
- **FR-003**: O sistema MUST persistir cada verificação exatamente uma vez com: endpoint,
  organização, origem (automática ou manual), data/hora de início (UTC), resultado (sucesso/falha), código HTTP quando houver,
  tempo de resposta em milissegundos, categoria e mensagem legível do motivo da falha (PT-BR) e
  duração total da verificação.
- **FR-004**: O tempo de resposta MUST ser medido do início da requisição até o recebimento dos
  cabeçalhos da resposta; o sistema MUST NOT armazenar o corpo da resposta nem cabeçalhos do
  destino.
- **FR-005**: Cada verificação MUST terminar em no máximo o timeout configurado do endpoint; o
  sistema MUST NOT seguir redirecionamentos automaticamente.
- **FR-006**: Endpoints inativos ou excluídos MUST NOT ser verificados; ao criar, reativar ou
  alterar o intervalo de um endpoint, o agendamento MUST refletir a mudança sem intervenção manual,
  e a primeira verificação de um endpoint novo ou reativado MUST ocorrer em até 30 segundos.
- **FR-007**: O sistema MUST NOT iniciar uma nova verificação de um endpoint enquanto a anterior
  do mesmo endpoint estiver em andamento, e MUST executar cada verificação vencida uma única vez
  mesmo com mais de uma instância do serviço ativa.
- **FR-008**: A falha, a lentidão ou um erro inesperado na verificação de um endpoint MUST NOT
  atrasar, interromper ou cancelar as verificações dos demais nem o agendamento do próprio endpoint;
  um erro inesperado MUST ser registrado como falha daquela verificação.
- **FR-009**: Após reinício do serviço, o agendamento MUST ser reconciliado com os endpoints ativos
  persistidos; verificações vencidas durante a parada MUST resultar em no máximo uma execução
  imediata por endpoint, sem reposição em lote.
- **FR-010**: O sistema MUST limitar a concorrência total de verificações e distribuir no tempo as
  execuções com o mesmo intervalo, para proteger o servidor e os destinos.
- **FR-011**: O sistema MUST manter, por endpoint, o estado atual: **Online**, **Offline**,
  **Aguardando verificação** ou **Pausado**, o número de falhas consecutivas, o resultado e o
  horário da última verificação e o horário da última mudança de estado.
- **FR-012**: Um endpoint MUST passar a Offline somente ao atingir o limite configurável de falhas
  consecutivas (padrão: 3, entre 1 e 10), único e global para todos os endpoints e definido por
  ambiente (não é configurável por endpoint nem por organização), e MUST voltar a Online na primeira verificação bem-sucedida
  seguinte; qualquer sucesso MUST zerar a contagem de falhas consecutivas.
- **FR-013**: O estado e a contagem MUST ser derivados das verificações persistidas e atualizados de
  forma consistente com o registro de cada verificação, sem que duas verificações concorrentes
  possam corromper a contagem.
- **FR-014**: Desativar um endpoint MUST colocá-lo em "Pausado" preservando as informações da última
  verificação; reativá-lo MUST zerar a contagem de falhas e colocá-lo em "Aguardando verificação"
  até o primeiro resultado.
- **FR-015**: A API MUST expor o estado atual de cada endpoint na listagem e nos detalhes de
  endpoints, e MUST permitir filtrar a listagem por estado.
- **FR-016**: A API MUST expor o histórico de verificações de um endpoint ordenado da mais recente
  para a mais antiga, paginado (20 itens por padrão, máximo 100), filtrável por período (início e
  fim), resultado (sucesso/falha) e código HTTP, juntamente com o resumo do conjunto filtrado (total
  de verificações, taxa de sucesso e tempo médio de resposta das verificações com resposta).
- **FR-017**: Filtros inválidos (período invertido ou maior que o período de retenção, resultado
  desconhecido, código fora de 100–599, página ou tamanho inválidos) MUST resultar em erro de
  validação com mensagens por campo em PT-BR.
- **FR-018**: O sistema MUST impedir verificações para destinos internos: antes de abrir cada
  conexão, o endereço efetivamente usado MUST ser validado e verificações para endereços de
  loopback, redes privadas, link-local (incluindo metadados de nuvem), unique-local IPv6, multicast
  ou não especificados MUST ser bloqueadas e registradas como falha "destino não permitido", sem
  qualquer conexão com o destino.
- **FR-019**: A proteção do FR-018 MUST valer também quando o nome de domínio resolver para mais de
  um endereço (basta um endereço bloqueado para bloquear) e MUST validar o endereço usado na
  conexão, e não apenas o resolvido anteriormente.
- **FR-020**: Estado e histórico MUST ser sempre filtrados pela organização autenticada; acesso a
  recursos de outra organização MUST responder exatamente como recurso inexistente, e testes MUST
  provar a negação de acesso cruzado para estado e histórico.
- **FR-021**: Endpoints excluídos MUST desaparecer de estados, listas e do agendamento, e suas
  verificações já registradas MUST ser preservadas internamente (conforme a feature 001) mas não
  expostas pela API de histórico.
- **FR-022**: O sistema MUST remover automaticamente verificações mais antigas que o período de
  retenção configurável (padrão: 30 dias), sem alterar o estado atual dos endpoints.
- **FR-023**: O frontend MUST exibir, na lista de endpoints, um indicador de estado (Online,
  Offline, Aguardando, Pausado) com o horário da última verificação, e permitir filtrar por estado;
  nos detalhes, MUST exibir o cartão de estado atual, o botão "Verificar agora" e o histórico paginado com filtros e resumo,
  tratando carregamento, vazio e erro, tudo em PT-BR e com horários no fuso do navegador.
- **FR-024**: O sistema MUST registrar logs estruturados dos eventos do monitoramento (execução
  concluída, mudança de estado, bloqueio de destino, erro inesperado) com identificadores de
  correlação, sem registrar URLs completas com credenciais ou parâmetros sensíveis, cabeçalhos ou
  segredos.
- **FR-025**: O limite de falhas consecutivas, o período de retenção, a concorrência máxima e o
  limite de leitura de resposta MUST ser configuráveis por ambiente, com valores padrão seguros.
- **FR-026**: O sistema MUST permitir que o usuário autenticado dispare uma verificação imediata de
  um endpoint ativo da sua organização ("Verificar agora"). O pedido MUST ser aceito sem esperar a
  conclusão; a verificação MUST seguir as mesmas regras de execução, bloqueio de destinos, registro
  e atualização de estado das automáticas, ser marcada como manual no histórico e MUST NOT alterar o
  ritmo das verificações automáticas.
- **FR-027**: O sistema MUST recusar o pedido manual quando o endpoint estiver pausado ou excluído
  (como recurso inexistente, se excluído ou de outra organização), quando já houver verificação desse
  endpoint em andamento (conflito, sem criar execução duplicada) ou quando o usuário exceder o limite
  de pedidos manuais (padrão: 10 por minuto por usuário, configurável), respondendo com mensagem em
  PT-BR e, no limite, com o tempo de espera.

### Key Entities *(include if feature involves data)*

- **Verificação (CheckResult)**: Resultado de uma execução para um endpoint: organização, endpoint, origem (automática ou manual),
  início (UTC), resultado, código HTTP opcional, tempo de resposta, categoria e mensagem de falha,
  duração. Imutável depois de gravada; pertence a uma única organização.
- **Estado do endpoint (EndpointHealth)**: Situação atual de um endpoint: estado (Online, Offline,
  Aguardando, Pausado), falhas consecutivas, última verificação (horário, resultado, código, tempo),
  última mudança de estado e próxima execução prevista. Um por endpoint, derivado das verificações.
- **Política de monitoramento**: Parâmetros de plataforma: limite de falhas consecutivas, retenção
  do histórico, concorrência máxima, tempo e tamanho máximos de leitura.
- **Endpoint / Grupo / Organização**: Existentes nas features 001 e 002; o endpoint fornece
  configuração (URL, método, intervalo, timeout, códigos esperados, ativo) e a organização delimita
  o acesso.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um endpoint ativo recém-criado tem sua primeira verificação registrada em até 30
  segundos e as seguintes dentro de ±10 segundos do intervalo configurado em pelo menos 95% das
  execuções, com até 1.000 endpoints ativos.
- **SC-002**: 100% das verificações executadas aparecem no histórico exatamente uma vez,
  inclusive com falhas de destino, em testes com reinícios do serviço e duas instâncias ativas.
- **SC-003**: Um endpoint só aparece como Offline após o número configurado de falhas consecutivas
  e volta a Online na primeira verificação bem-sucedida, em 100% dos cenários de teste de transição.
- **SC-004**: A verificação de um destino lento ou indisponível não atrasa em mais de 10 segundos a
  execução dos demais endpoints no mesmo intervalo.
- **SC-005**: Nenhuma conexão é aberta para destinos internos nos testes de bloqueio (loopback,
  privados, link-local, metadados de nuvem, IPv6 interno, nomes que resolvem para esses endereços,
  rebinding e redirecionamentos), com 0 exceções.
- **SC-006**: O histórico filtrado e paginado de um endpoint com 100.000 verificações responde em
  até 1 segundo para 95% das consultas.
- **SC-007**: Em testes com duas organizações, 0 estados ou verificações de uma organização são
  visíveis para outra, inclusive por identificador direto (resposta igual à de recurso inexistente).
- **SC-008**: O usuário identifica o estado de qualquer endpoint (online, offline, aguardando ou
  pausado) e o horário da última verificação na lista, sem abrir os detalhes, em 100% dos casos.
- **SC-009**: Nenhum log produzido pelos fluxos de monitoramento contém corpo de resposta,
  cabeçalhos, credenciais de URL ou segredos, comprovado por teste automatizado de higiene de logs.
- **SC-010**: Um pedido de "Verificar agora" é aceito em menos de 1 segundo e, para um destino
  saudável, o resultado aparece no histórico e no estado em até 10 segundos; pedidos duplicados ou
  acima do limite nunca geram execuções extras.

## Assumptions

- **Escopo**: Esta feature cobre apenas execução de verificações, registro de resultados, estado
  atual e histórico. **Incidentes** (abertura, fechamento, duração, resolução manual),
  **notificações** e **dashboard** são features futuras que consumirão o estado e o histórico daqui.
- **Limite de falhas consecutivas**: é um parâmetro de plataforma (padrão 3, entre 1 e 10), não uma
  configuração por endpoint nesta entrega; a configuração por endpoint pode vir depois sem alterar o
  histórico.
- **Recuperação**: uma única verificação bem-sucedida após Offline restabelece o estado Online;
  confirmações adicionais de recuperação não são exigidas.
- **Redirecionamentos**: não são seguidos, de modo que o usuário monitora exatamente a URL
  cadastrada; um redirecionamento esperado deve constar na lista de códigos esperados.
- **Requisição**: as verificações enviam apenas método, URL e um User-Agent identificável do
  UptimeX; não há cabeçalhos, corpo ou autenticação configuráveis nesta entrega (métodos com corpo,
  como POST, enviam corpo vazio).
- **Retenção**: 30 dias por padrão, configurável; não há exportação do histórico nesta entrega.
- **Tamanho de leitura**: apenas o necessário para receber os cabeçalhos e descartar um trecho
  pequeno do corpo; nada é armazenado.
- **Bloqueio de destinos**: aplicado no momento da verificação (fonte de verdade); a validação de
  cadastro da feature 001 permanece inalterada. Em ambiente de desenvolvimento e testes é possível
  permitir destinos locais por configuração explícita, nunca por padrão.
- **Verificação manual**: assíncrona (o pedido é aceito e o resultado aparece no histórico e no estado
  quando terminar); conta para falhas consecutivas e estado como qualquer outra; limite padrão de 10
  pedidos por minuto por usuário.
- **Fora desta entrega**: múltiplas regiões, gráficos de latência, relatórios de SLA e
  cabeçalhos/corpo personalizados.
- **Dependências**: usa o cadastro de endpoints e grupos (feature 001) e a autenticação e o
  isolamento por organização (feature 002); a interface em PT-BR segue o frontend existente.
- **Tecnologia**: as decisões de como agendar, distribuir e persistir ficam para o plano, que deve
  seguir a constituição vigente (v1.2.1).
