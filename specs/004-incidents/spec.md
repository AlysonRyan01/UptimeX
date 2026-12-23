# Feature Specification: Incidentes de Indisponibilidade

**Feature Branch**: `004-incidents`

**Created**: 2026-12-22

**Status**: Draft

**Input**: User description: "004-incidents — abrir incidentes automaticamente quando um endpoint passa a Offline, registrar início e recuperação, calcular duração, permitir resolução manual com descrição, listar o histórico de incidentes por endpoint e da organização e calcular a disponibilidade do período, com isolamento por organização. Fora do escopo: notificações e dashboard em tempo real."

## Clarifications

### Session 2026-12-22

- Q: Quando um endpoint com incidente aberto é desativado (pausado), o que deve acontecer com o incidente? → A: Manter o incidente aberto, marcado como "pausado", sem contar o tempo pausado, e encerrá-lo só na reativação como "encerrado por reativação" (FR-012, US5 cenários 2 e 3).
- Q: O início do incidente deve ser a primeira falha da sequência ou o momento em que o endpoint foi declarado Offline? → A: A primeira falha da sequência que levou ao Offline (FR-002).
- Q: Os incidentes devem ser mantidos para sempre ou apagados após um prazo? → A: Mantidos indefinidamente; nenhuma limpeza de incidentes nesta entrega (FR-022).
- Q: Como a disponibilidade da organização deve ser calculada? → A: Média simples dos percentuais de disponibilidade de cada endpoint (FR-017, FR-018).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Registrar automaticamente a indisponibilidade como incidente (Priority: P1)

Quando um endpoint monitorado passa a Offline, o sistema abre sozinho um incidente que registra o
momento em que a indisponibilidade começou e o motivo da falha. Quando o endpoint volta a ficar
Online, o incidente é encerrado com o momento da recuperação e a duração total. O usuário não
precisa fazer nada para que a indisponibilidade fique registrada.

**Why this priority**: é o núcleo da feature: sem incidente aberto e fechado automaticamente não há
histórico de indisponibilidade, nem base para notificações e dashboard futuros.

**Independent Test**: levar um endpoint a Offline (falhas consecutivas até o limite) e verificar que
um incidente aberto passa a existir; fazê-lo voltar a Online e verificar que o mesmo incidente foi
encerrado com início, fim e duração coerentes.

**Acceptance Scenarios**:

1. **Given** um endpoint Online, **When** ele atinge o limite de falhas consecutivas e passa a
   Offline, **Then** exatamente um incidente aberto é criado, com o momento do início da
   indisponibilidade e o motivo da última falha.
2. **Given** um endpoint com incidente aberto, **When** novas verificações continuam falhando,
   **Then** nenhum incidente adicional é criado e o incidente aberto permanece o mesmo.
3. **Given** um endpoint com incidente aberto, **When** uma verificação tem sucesso e o endpoint
   volta a Online, **Then** o incidente é encerrado com o momento da recuperação e a duração total
   (do início à recuperação).
4. **Given** um endpoint que já teve um incidente encerrado, **When** ele volta a ficar Offline,
   **Then** um novo incidente é aberto, independente do anterior.
5. **Given** um endpoint com falhas abaixo do limite (ainda não Offline), **When** uma verificação
   tem sucesso, **Then** nenhum incidente é criado.

---

### User Story 2 - Consultar incidentes de um endpoint e da organização (Priority: P1)

O usuário abre os detalhes de um endpoint e vê se há incidente em andamento e o histórico de
incidentes (início, fim, duração, motivo, situação). Também pode ver a lista de incidentes de toda a
organização, filtrando por situação (abertos, resolvidos), por endpoint e por período.

**Why this priority**: sem consulta o registro não tem valor para o usuário; é o que permite agir e
entender o que aconteceu.

**Independent Test**: com incidentes abertos e encerrados de vários endpoints, consultar a lista da
organização e a de um endpoint com filtros e conferir ordenação, paginação e conteúdo.

**Acceptance Scenarios**:

1. **Given** incidentes abertos e resolvidos, **When** o usuário lista os incidentes da organização,
   **Then** vê os mais recentes primeiro, com endpoint, início, fim (se houver), duração e situação,
   de forma paginada.
2. **Given** a lista, **When** o usuário filtra por situação, endpoint e período, **Then** vê apenas
   os incidentes que atendem a todos os filtros.
3. **Given** um incidente aberto, **When** o usuário vê a lista ou os detalhes, **Then** a duração
   mostrada é o tempo decorrido até agora, claramente marcada como "em andamento".
4. **Given** os detalhes de um endpoint, **When** há incidente em andamento, **Then** isso aparece em
   destaque junto ao estado atual do endpoint.
5. **Given** filtros inválidos (período invertido, situação desconhecida), **When** o usuário
   consulta, **Then** recebe mensagem clara indicando o campo inválido.

---

### User Story 3 - Resolver manualmente um incidente com descrição (Priority: P2)

O usuário pode encerrar manualmente um incidente aberto informando uma descrição (por exemplo, a
causa ou a ação tomada). O incidente passa a constar como resolvido manualmente, com a descrição,
quem resolveu e quando, e pode receber a descrição também quando encerrado automaticamente.

**Why this priority**: a constituição exige resolução manual com descrição; complementa o registro
automático, mas o produto já entrega valor sem ela.

**Independent Test**: com um incidente aberto, resolvê-lo com descrição e conferir situação, autor,
horário e descrição; tentar resolver de novo ou sem descrição e conferir a recusa.

**Acceptance Scenarios**:

1. **Given** um incidente aberto, **When** o usuário o resolve informando uma descrição, **Then** o
   incidente é encerrado como resolvido manualmente, com a descrição, o autor e o horário.
2. **Given** um incidente já encerrado, **When** o usuário tenta resolvê-lo, **Then** a ação é
   recusada com mensagem clara.
3. **Given** uma descrição vazia ou acima do tamanho máximo, **When** o usuário tenta resolver,
   **Then** recebe erro de validação por campo e o incidente permanece aberto.
4. **Given** um incidente encerrado automaticamente, **When** o usuário acrescenta ou edita a
   descrição (nota pós-incidente), **Then** a descrição é salva sem alterar início, fim ou duração.
5. **Given** um incidente resolvido manualmente com o endpoint ainda Offline, **When** as
   verificações continuam falhando, **Then** nenhum novo incidente é aberto até o endpoint voltar a
   Online e depois ficar Offline novamente.

---

### User Story 4 - Ver a disponibilidade de um período (Priority: P2)

O usuário vê, para um endpoint e para a organização, a disponibilidade percentual de um período
(últimas 24 horas, 7 dias, 30 dias ou intervalo escolhido), o número de incidentes e o tempo total
de indisponibilidade, calculados a partir dos incidentes.

**Why this priority**: transforma os incidentes em um indicador útil (SLA/uptime), mas depende do
registro e da consulta das histórias anteriores.

**Independent Test**: com incidentes de duração conhecida dentro de um período, conferir que o
percentual de disponibilidade e o tempo total de indisponibilidade batem com o cálculo esperado.

**Acceptance Scenarios**:

1. **Given** incidentes encerrados e um em andamento num período, **When** o usuário consulta a
   disponibilidade, **Then** vê o percentual, a contagem de incidentes e o tempo total fora do ar,
   incluindo a parte já decorrida do incidente em andamento.
2. **Given** um incidente que começou antes do período e terminou dentro dele, **When** a
   disponibilidade é calculada, **Then** só a parte do incidente dentro do período conta.
3. **Given** um endpoint criado no meio do período, **When** a disponibilidade é calculada, **Then**
   o período considerado começa na criação (ou na primeira verificação), sem penalizar o tempo em
   que o endpoint não existia.
4. **Given** um período sem incidentes, **When** a disponibilidade é consultada, **Then** o valor é
   100% e a contagem de incidentes é zero.
5. **Given** um endpoint pausado durante parte do período, **When** a disponibilidade é calculada,
   **Then** o tempo pausado não conta nem como disponível nem como indisponível.

---

### User Story 5 - Consistência e isolamento dos incidentes (Priority: P1)

Os incidentes são sempre coerentes com o estado dos endpoints (no máximo um incidente aberto por
endpoint, mesmo com mais de uma instância do serviço) e cada organização só vê e altera os seus.
Desativar ou excluir um endpoint trata corretamente o incidente aberto.

**Why this priority**: incidentes duplicados, órfãos ou de outra organização destroem a confiança no
registro e violam o isolamento exigido pelo produto.

**Independent Test**: provocar transições concorrentes de estado, desativar/reativar/excluir
endpoints com incidente aberto e tentar acessar incidentes de outra organização.

**Acceptance Scenarios**:

1. **Given** várias verificações concluindo quase ao mesmo tempo para o mesmo endpoint, **When** ele
   passa a Offline, **Then** há exatamente um incidente aberto.
2. **Given** um endpoint com incidente aberto, **When** o usuário o desativa, **Then** o incidente
   permanece aberto, marcado como "monitoramento pausado", e não conta como indisponibilidade nem
   como disponibilidade no período pausado.
3. **Given** um endpoint desativado com incidente aberto, **When** ele é reativado, **Then** o
   estado volta a Aguardando e o incidente é encerrado como "encerrado por reativação" no momento da
   reativação, sem inventar uma recuperação.
4. **Given** um endpoint com incidente aberto, **When** o usuário o exclui, **Then** o incidente é
   encerrado como "encerrado por exclusão" e seu histórico é preservado, sem aparecer nas listas
   de endpoints ativos.
5. **Given** um usuário de outra organização, **When** ele tenta consultar, resolver ou anotar um
   incidente que não é seu, **Then** recebe a mesma resposta de "não encontrado" de um incidente
   inexistente.

---

### Edge Cases

- **Reinício do serviço com incidente aberto**: o incidente permanece aberto e correto; não é
  duplicado nem fechado indevidamente.
- **Endpoint que oscila** (Offline, Online, Offline em minutos): cada ciclo gera incidente próprio,
  sem mesclagem automática.
- **Incidente aberto sem nenhuma nova verificação** (por exemplo, serviço parado): permanece aberto
  e a duração em andamento continua crescendo até haver recuperação.
- **Alteração do limite de falhas consecutivas**: vale para as próximas transições; incidentes já
  abertos não são alterados.
- **Endpoint cuja URL foi editada durante um incidente**: o incidente continua o mesmo; a mudança
  de configuração não o encerra por si só.
- **Resolução manual concorrente com recuperação automática**: o primeiro encerramento prevalece e o
  segundo é recusado com mensagem clara (sem perder a descrição enviada pelo usuário na nota).
- **Retenção**: incidentes são mantidos por mais tempo que o histórico de verificações; a retenção
  das verificações não apaga incidentes.
- **Fusos horários**: todos os horários são armazenados em UTC e exibidos no fuso do usuário.
- **Muitos incidentes**: as listas são paginadas e o cálculo de disponibilidade permanece rápido.
- **Descrição com conteúdo especial**: é tratada como texto simples, nunca interpretada como marcação.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema MUST abrir automaticamente um incidente quando um endpoint passa a Offline,
  registrando o endpoint, a organização, o momento de início da indisponibilidade e o motivo da
  falha que a confirmou.
- **FR-002**: O momento de início do incidente MUST ser o da primeira falha da sequência de falhas
  consecutivas que levou ao estado Offline, de modo que a duração reflita a indisponibilidade real
  e não apenas o instante em que o limite foi atingido.
- **FR-003**: O sistema MUST manter no máximo um incidente aberto por endpoint, inclusive com
  múltiplas instâncias do serviço e verificações concorrentes.
- **FR-004**: O sistema MUST encerrar automaticamente o incidente aberto quando o endpoint volta a
  Online, registrando o momento da recuperação e calculando a duração total.
- **FR-005**: Falhas adicionais enquanto o incidente está aberto MUST NOT criar novos incidentes.
- **FR-006**: Cada incidente MUST ter uma situação: **Aberto**, **Resolvido automaticamente**,
  **Resolvido manualmente**, **Encerrado por reativação** ou **Encerrado por exclusão**.
- **FR-007**: A abertura e o encerramento do incidente MUST ocorrer de forma consistente com a
  mudança de estado do endpoint que os causou: não pode haver estado Offline sem incidente aberto
  nem incidente aberto com o endpoint Online. Exceções: endpoints pausados (FR-012) e endpoints
  Offline cujo incidente foi resolvido manualmente (FR-010).
- **FR-008**: O sistema MUST permitir ao usuário resolver manualmente um incidente aberto da sua
  organização, informando uma descrição obrigatória (1 a 1.000 caracteres), registrando autor e
  horário; incidentes já encerrados MUST ser recusados com mensagem clara.
- **FR-009**: O sistema MUST permitir acrescentar ou editar uma descrição (nota) em qualquer
  incidente da organização, inclusive encerrados, sem alterar início, fim, duração ou situação.
- **FR-010**: Após uma resolução manual com o endpoint ainda Offline, o sistema MUST NOT abrir novo
  incidente até que o endpoint volte a Online e depois fique Offline novamente.
- **FR-011**: A resolução manual e a recuperação automática concorrentes MUST resultar em um único
  encerramento; o segundo MUST ser recusado.
- **FR-012**: Ao desativar um endpoint com incidente aberto, o sistema MUST manter o incidente
  aberto e marcá-lo como pausado; o tempo pausado MUST NOT contar nem como disponibilidade nem como
  indisponibilidade. Ao reativar, o incidente MUST ser encerrado como "encerrado por reativação" no
  momento da reativação.
- **FR-013**: Ao excluir um endpoint com incidente aberto, o sistema MUST encerrar o incidente como
  "encerrado por exclusão", preservando o histórico de incidentes do endpoint.
- **FR-014**: A API MUST listar os incidentes da organização, do mais recente para o mais antigo,
  de forma paginada, com filtros por situação (abertos ou encerrados), endpoint e período, e MUST
  listar os incidentes de um endpoint específico com os mesmos filtros de situação e período.
- **FR-015**: Cada incidente exposto MUST incluir: identificador, endpoint (id e nome), início,
  fim (quando houver), duração (final ou em andamento), situação, motivo da falha, descrição, autor
  e horário da resolução manual (quando houver) e indicação de monitoramento pausado.
- **FR-016**: Filtros inválidos (período invertido, situação desconhecida, paginação fora dos
  limites) MUST ser recusados com erro de validação por campo e mensagem em português.
- **FR-017**: A API MUST expor a disponibilidade de um período para um endpoint e para a
  organização: percentual, número de incidentes, tempo total de indisponibilidade e o intervalo
  efetivamente considerado.
- **FR-018**: O cálculo de disponibilidade MUST considerar apenas a parte de cada incidente dentro
  do período, incluir o tempo decorrido de incidentes abertos, excluir tempo pausado e iniciar o
  período de um endpoint na sua criação quando esta for posterior ao início do período.
  A disponibilidade da organização MUST ser a média simples dos percentuais dos endpoints com tempo
  monitorado no período; endpoints sem dados (FR-019) não entram na média.
- **FR-019**: A disponibilidade de um período sem tempo monitorado MUST ser indicada como "sem
  dados", e não como 0% ou 100%.
- **FR-020**: Incidentes, notas e disponibilidade MUST ser sempre filtrados pela organização
  autenticada; acesso a incidente de outra organização MUST responder como recurso inexistente.
- **FR-021**: O frontend MUST exibir nos detalhes do endpoint o incidente em andamento (se houver)
  e o histórico de incidentes do endpoint, oferecer uma lista de incidentes da organização com os
  filtros do FR-014, a ação de resolver com descrição, o campo de nota e a disponibilidade do
  período, em português, com estados de carregamento, vazio e erro.
- **FR-022**: O sistema MUST manter os incidentes por tempo indeterminado, sem serem apagados
  pela limpeza do histórico de verificações; esta entrega não inclui limpeza de incidentes.
- **FR-023**: O sistema MUST registrar logs estruturados de abertura, encerramento (com a situação)
  e resolução manual de incidentes, com identificadores e sem incluir URLs, descrições, tokens ou
  segredos.
- **FR-024**: A abertura e o encerramento automáticos MUST ocorrer em até alguns segundos após a
  verificação que causou a mudança de estado, sem depender de nenhuma requisição do usuário.

### Key Entities

- **Incidente (Incident)**: período de indisponibilidade de um endpoint. Atributos: organização,
  endpoint, início, fim (opcional), situação, motivo da falha, descrição, resolvido por e quando
  (se manual), indicação de monitoramento pausado. A duração é derivada. Um endpoint tem no máximo
  um incidente aberto por vez e pode ter vários encerrados.
- **Disponibilidade (Availability)**: resultado calculado, não armazenado, para um endpoint ou para
  a organização em um período: percentual, tempo monitorado, tempo indisponível e número de
  incidentes.
- **Endpoint e Estado de saúde (features 001 e 003)**: fonte das transições Offline/Online que
  abrem e encerram incidentes.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Em 100% das transições para Offline há exatamente um incidente aberto para o endpoint
  em até 10 segundos após a verificação que causou a transição, sem duplicatas mesmo com mais de uma
  instância do serviço.
- **SC-002**: Em 100% das recuperações o incidente é encerrado em até 10 segundos com duração
  igual à diferença entre início e recuperação (erro de no máximo 1 segundo).
- **SC-003**: Nenhum endpoint Offline e ativo fica sem incidente aberto (salvo após resolução
  manual, FR-010), e nenhum endpoint ativo e Online fica com incidente aberto, em nenhum dos cenários de teste de concorrência e reinício.
- **SC-004**: Usuários resolvem um incidente aberto, com descrição, em menos de 1 minuto a partir
  dos detalhes do endpoint.
- **SC-005**: A lista de incidentes e o cálculo de disponibilidade respondem em menos de 1 segundo
  para uma organização com 100.000 incidentes.
- **SC-006**: O percentual de disponibilidade calculado coincide com o valor esperado (tolerância
  de 0,01 ponto percentual) em todos os cenários de referência: incidente dentro, parcialmente
  dentro, em andamento, pausado e endpoint criado no meio do período.
- **SC-007**: Em testes de acesso entre organizações, 0 incidentes, notas ou métricas de outra
  organização são visíveis ou alteráveis.
- **SC-008**: 0 URLs, descrições, tokens ou segredos aparecem nos logs do monitoramento de
  incidentes em todos os cenários de teste.

## Assumptions

- O incidente nasce da transição de estado já definida pela feature 003 (limite global de falhas
  consecutivas, padrão 3); esta feature não altera como o estado Offline é determinado.
- A duração de um incidente aberto é calculada até o momento da consulta; a de um incidente
  encerrado é fixa.
- O início do incidente é o da primeira falha da sequência que levou ao Offline (FR-002); o motivo
  registrado é o da falha que confirmou o estado Offline.
- Resolver manualmente um incidente não altera o estado do endpoint nem as verificações; se ele
  continuar falhando, permanece Offline sem novo incidente até se recuperar (FR-010).
- Todos os usuários da organização podem consultar e resolver incidentes; não há perfis de
  permissão distintos nesta entrega (o MVP tem um usuário por organização).
- Notificações (WhatsApp ou outro canal), painel em tempo real, comentários em thread, atribuição a
  responsáveis, severidade, janelas de manutenção programadas e relatórios de SLA exportáveis ficam
  fora desta entrega; a atualização da interface é por consulta periódica, como na feature 003.
- A retenção de incidentes é indeterminada (FR-022); o volume esperado (poucos incidentes
  por endpoint) não exige arquivamento nesta entrega.
- **Dependências**: usa o monitoramento (feature 003), o cadastro de endpoints (001) e a autenticação
  e o isolamento por organização (002); a interface em português segue o frontend existente.
- **Tecnologia**: as decisões de como detectar a transição, garantir unicidade e calcular a
  disponibilidade ficam para o plano, respeitando a constituição do projeto.
