# Feature Specification: Dashboard da Organização em Tempo Real

**Feature Branch**: `006-dashboard`

**Created**: 2026-12-23

**Status**: Draft

**Input**: User description: "006-dashboard — visão geral da organização em tempo real (SignalR): total de endpoints monitorados, online/offline, disponibilidade geral, tempo médio de resposta, incidentes ativos e últimas verificações, derivados de dados persistidos e com isolamento por organização."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ver a situação geral da organização (Priority: P1)

Ao entrar no UptimeX, o usuário vê em uma única tela quantos endpoints são monitorados, quantos estão
online e offline, qual a disponibilidade geral e o tempo médio de resposta do período, sem precisar
abrir endpoint por endpoint.

**Why this priority**: é o núcleo da feature; sozinha já responde à pergunta "está tudo funcionando?".

**Independent Test**: com endpoints em estados conhecidos e verificações e incidentes de valores
conhecidos, abrir o dashboard e conferir cada indicador contra o cálculo esperado.

**Acceptance Scenarios**:

1. **Given** endpoints Online, Offline, Aguardando e Pausados, **When** o usuário abre o dashboard,
   **Then** vê o total de endpoints e a contagem de cada estado, e a soma das contagens é igual ao total.
2. **Given** verificações e incidentes no período, **When** o dashboard é exibido, **Then** mostra a
   disponibilidade geral e o tempo médio de resposta, indicando o período considerado.
3. **Given** o período padrão de 24 horas, **When** o usuário escolhe 7 ou 30 dias, **Then** a
   disponibilidade e o tempo médio de resposta passam a refletir o período escolhido.
4. **Given** uma organização sem endpoints, **When** o usuário abre o dashboard, **Then** vê um estado
   vazio que orienta a cadastrar o primeiro endpoint.
5. **Given** endpoints ainda sem verificações, **When** o dashboard é exibido, **Then** os indicadores
   sem base de cálculo aparecem como "Sem dados", e não como 0 ou 100%.

---

### User Story 2 - Acompanhar as mudanças em tempo real (Priority: P1)

Com o dashboard aberto, o usuário vê novas verificações, mudanças de estado e incidentes aparecerem
sozinhos, sem recarregar a página.

**Why this priority**: a constituição exige observabilidade em tempo real; um painel desatualizado
pode fazer o usuário acreditar que está tudo bem durante uma queda.

**Independent Test**: com o dashboard aberto, levar um endpoint a Offline e depois recuperá-lo, e
conferir que contadores, incidentes e últimas verificações mudam sem qualquer ação do usuário.

**Acceptance Scenarios**:

1. **Given** o dashboard aberto, **When** um endpoint passa a Offline, **Then** as contagens e a lista
   de incidentes ativos se atualizam sozinhas.
2. **Given** o dashboard aberto, **When** uma verificação é concluída, **Then** ela aparece nas últimas
   verificações e o tempo médio de resposta é atualizado.
3. **Given** o dashboard aberto, **When** um endpoint é criado, editado, desativado, reativado ou
   excluído (em outra aba ou por outro usuário da organização), ou um incidente é resolvido
   manualmente, **Then** o painel reflete a mudança.
4. **Given** a atualização em tempo real interrompida, **When** o usuário olha o painel, **Then** há
   um aviso visível de que os dados podem estar desatualizados, com o horário da última atualização.
5. **Given** a conexão restabelecida, **When** o painel volta a receber atualizações, **Then** todos os
   dados são recarregados, incluindo o que mudou durante a interrupção.

---

### User Story 3 - Ver incidentes ativos e últimas verificações (Priority: P2)

O usuário vê quais incidentes estão em andamento e quais foram as verificações mais recentes, e a
partir de cada item abre os detalhes do endpoint.

**Why this priority**: transforma os números em ação; depende dos indicadores das histórias anteriores.

**Independent Test**: com incidentes abertos e verificações de vários endpoints, conferir conteúdo,
ordem, limites e a navegação a partir de cada item.

**Acceptance Scenarios**:

1. **Given** incidentes abertos, **When** o dashboard é exibido, **Then** mostra a quantidade total e
   lista os mais recentes, com endpoint, início, duração em andamento, motivo e a marca de
   monitoramento pausado quando for o caso.
2. **Given** verificações de vários endpoints, **When** o dashboard é exibido, **Then** lista as mais
   recentes primeiro, com endpoint, horário, resultado, código HTTP e tempo de resposta.
3. **Given** um item de qualquer das listas, **When** o usuário o seleciona, **Then** vai para os
   detalhes do endpoint; a lista de incidentes também leva à tela de incidentes (não há página de
   detalhe de um incidente).
4. **Given** nenhum incidente ativo, **When** o dashboard é exibido, **Then** há uma mensagem positiva
   de que não há incidentes em andamento.

---

### User Story 4 - Isolamento por organização (Priority: P1)

Cada usuário vê, na carga inicial e nas atualizações em tempo real, apenas dados da própria
organização.

**Why this priority**: isolamento multi-tenant é regra inegociável; o envio em tempo real é um novo
caminho de saída de dados.

**Independent Test**: com duas organizações e um dashboard aberto em cada uma, gerar eventos em uma
delas e conferir que a outra não recebe nem exibe nada.

**Acceptance Scenarios**:

1. **Given** duas organizações, **When** cada usuário abre o dashboard, **Then** os indicadores e as
   listas consideram somente a própria organização.
2. **Given** um dashboard aberto da organização B, **When** ocorrem verificações, mudanças de estado e
   incidentes na organização A, **Then** B não recebe nenhuma atualização sobre eles.
3. **Given** um visitante sem sessão válida, **When** tenta obter os dados ou assinar as atualizações,
   **Then** o acesso é recusado.
4. **Given** um usuário que saiu (logout) ou cuja sessão expirou sem renovação, **When** ocorrem novos
   eventos, **Then** ele deixa de receber atualizações.

---

### Edge Cases

- **Vários eventos ao mesmo tempo** (rajada de verificações): o painel pode agrupar atualizações, mas
  o resultado final é igual ao dos dados persistidos, respeitando o prazo de atualização.
- **Mais de uma instância do serviço**: o usuário recebe as atualizações independentemente de qual
  instância executou a verificação.
- **Endpoint excluído**: sai das contagens, médias e listas.
- **Endpoint pausado**: conta no total como Pausado, não como Online nem Offline; o tempo pausado não
  entra na disponibilidade.
- **Incidente resolvido manualmente com o endpoint ainda Offline**: deixa de ser ativo, mas o endpoint
  continua contado como Offline.
- **Verificações sem resposta** (timeout, falha de conexão): aparecem nas últimas verificações, mas não
  entram no tempo médio de resposta.
- **Aba aberta por muito tempo**: a sessão é renovada como no restante do sistema, sem interromper as
  atualizações; durações e janelas de período continuam avançando mesmo sem eventos.
- **Falha no envio em tempo real**: não afeta verificações, incidentes nem notificações.
- **Falha ao carregar**: o painel mostra o erro e permite tentar novamente.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema MUST oferecer um dashboard da organização autenticada, exibido como página
  inicial após o login.
- **FR-002**: O dashboard MUST mostrar o total de endpoints não excluídos e a contagem por estado
  (Online, Offline, Aguardando verificação, Pausado).
- **FR-003**: O dashboard MUST mostrar a disponibilidade geral do período, calculada pelas mesmas
  regras da feature 004 (média simples dos endpoints com tempo monitorado).
- **FR-004**: O dashboard MUST mostrar o tempo médio de resposta do período, considerando todas as
  verificações com resposta dos endpoints não excluídos da organização.
- **FR-005**: O usuário MUST poder escolher o período de disponibilidade e tempo de resposta entre
  24 horas (padrão), 7 dias e 30 dias. Contagens, incidentes ativos e últimas verificações refletem a
  situação atual, independentemente do período.
- **FR-006**: Indicadores sem base de cálculo MUST aparecer como "Sem dados".
- **FR-007**: O dashboard MUST mostrar a quantidade de incidentes ativos (abertos) e listar até os 10
  de início mais recente, com acesso à lista completa de incidentes.
- **FR-008**: O dashboard MUST listar as 20 verificações mais recentes da organização, da mais nova
  para a mais antiga.
- **FR-009**: Todos os indicadores e listas MUST ser derivados de dados persistidos e coerentes com o
  que as telas de endpoints e incidentes mostram para o mesmo período.
- **FR-010**: Com o dashboard aberto, o sistema MUST atualizá-lo automaticamente após verificação
  concluída, mudança de estado, abertura ou encerramento de incidente e alteração de endpoint, sem
  ação do usuário.
- **FR-011**: O dashboard MUST indicar o horário da última atualização e avisar quando a atualização
  em tempo real estiver indisponível; nesse caso MUST continuar se atualizando por consulta periódica
  e MUST tentar reconectar sozinho.
- **FR-012**: Ao reconectar, o dashboard MUST recarregar o estado completo, sem depender de eventos
  perdidos.
- **FR-013**: Consultas e atualizações em tempo real MUST exigir sessão válida e ser restritas no
  servidor à organização autenticada; o cliente MUST NOT poder escolher a organização observada.
- **FR-014**: Após logout ou expiração da sessão sem renovação, o sistema MUST parar de enviar
  atualizações àquela conexão.
- **FR-015**: Falhas na entrega em tempo real MUST NOT afetar verificações, incidentes nem
  notificações.
- **FR-016**: Atualizações e logs MUST NOT conter segredos, tokens ou URLs de endpoints.
- **FR-017**: O dashboard MUST ser apresentado em português, com horários no fuso do navegador e
  estados de carregamento, vazio e erro.

- **FR-018**: O dashboard e as demais telas autenticadas MUST seguir a mesma identidade visual,
  definida em [design.md](./design.md): menu lateral, barra superior e conteúdo em cartões, mantendo
  a marca UptimeX e sem alterar o comportamento das telas existentes.
- **FR-019**: A interface MUST ser utilizável de 360px de largura até telas grandes; em telas
  estreitas o menu lateral MUST ser recolhível.

### Key Entities *(include if feature involves data)*

- **Visão geral (Dashboard)**: resultado calculado para uma organização e um período: contagens por
  estado, disponibilidade geral, tempo médio de resposta, incidentes ativos e últimas verificações.
  Não introduz novos registros de negócio.
- **Endpoint e Estado de saúde (001 e 003)**: fonte das contagens por estado.
- **Verificação (003)**: fonte do tempo de resposta e das últimas verificações.
- **Incidente e Disponibilidade (004)**: fonte dos incidentes ativos e da disponibilidade.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: O usuário identifica se há algum endpoint fora do ar em até 5 segundos após entrar no
  sistema, sem nenhum clique.
- **SC-002**: O dashboard aparece completo em menos de 2 segundos para uma organização com 100
  endpoints e 1.000.000 de verificações retidas, em 95% das cargas.
- **SC-003**: Em 95% dos casos, uma verificação concluída ou mudança de estado aparece no painel
  aberto em até 5 segundos.
- **SC-004**: Em 100% dos cenários de referência, os indicadores coincidem com os valores esperados
  (tolerância de 0,01 ponto percentual na disponibilidade e 1 ms no tempo médio).
- **SC-005**: Após uma interrupção de rede, o painel volta a estar correto em até 30 segundos depois
  que a conexão retorna, sem recarregar a página.
- **SC-006**: Em testes com duas organizações, 0 dados ou atualizações de uma chegam à outra.

## Assumptions

- Todos os usuários da organização veem o mesmo dashboard; não há perfis de permissão.
- O tempo médio de resposta é a média das verificações (automáticas e manuais), não a média por
  endpoint; verificações com falha que receberam resposta também entram.
- O período de 30 dias acompanha a retenção padrão das verificações (feature 003); com retenção menor,
  o tempo médio considera apenas o que ainda existe.
- Fora desta entrega: gráficos de série temporal, personalização de widgets, filtros por grupo,
  dashboard público, exportação e atualização em tempo real das demais telas, que mantêm a consulta
  periódica atual.
- O visual segue o template Horizon UI (licença MIT), recriado na tecnologia atual do frontend; as
  telas de login e cadastro recebem as mesmas cores e fonte. Modo escuro e layout da direita para a
  esquerda ficam fora.
- Dependências: features 001 a 004. A feature 005 não é necessária para o dashboard.
- A tecnologia de tempo real é a definida na constituição (SignalR); os detalhes ficam para o plano.
