# Feature Specification: Notificações de Incidentes por WhatsApp

**Feature Branch**: `005-notifications`

**Created**: 2026-12-22

**Status**: Draft

**Input**: User description: "005-notifications — avisar por WhatsApp os usuários da organização quando um incidente é aberto e quando ele é resolvido, com preferências por usuário, envio confiável (sem duplicar e sem atrapalhar o monitoramento) e histórico dos avisos enviados, com isolamento por organização."

## Clarifications

### Session 2026-12-22

- Q: Quem na organização deve receber os avisos de incidente por padrão? → A: Todos os usuários da organização, com os avisos ligados por padrão; cada um pode desligar os próprios (FR-001, FR-008, US3 cenário 3).
- Q: Por quanto tempo o sistema deve continuar tentando enviar um aviso antes de marcá-lo como falho? → A: 15 minutos, contados a partir da criação do aviso (FR-011, SC-004).
- Q: Se o aviso de abertura falhou de vez e o incidente é resolvido, o usuário recebe a resolução? → A: Não; só recebe a resolução quem teve a abertura enviada com sucesso (FR-004, US2 cenário 4).
- Q: Na resolução manual, o texto da descrição vai na mensagem de WhatsApp? → A: Não; a mensagem informa quem resolveu e que há uma descrição no incidente, sem repetir o texto (FR-005, FR-015, FR-016).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ser avisado quando um endpoint cai (Priority: P1)

Quando o sistema abre um incidente para um endpoint (ele ficou Offline), os usuários da organização
recebem uma mensagem de WhatsApp dizendo qual endpoint caiu, desde quando e o motivo resumido da
falha. O usuário não precisa estar com o sistema aberto para saber que algo está fora do ar.

**Why this priority**: é o motivo de existir de um monitor: avisar a tempo. Sem o aviso, os
incidentes só são vistos por quem abrir a tela.

**Independent Test**: derrubar um endpoint monitorado até o incidente abrir e conferir que cada
usuário elegível da organização recebe exatamente uma mensagem de abertura com nome do endpoint,
horário de início e motivo, e que usuários de outra organização não recebem nada.

**Acceptance Scenarios**:

1. **Given** um endpoint Online e usuários da organização com WhatsApp cadastrado, **When** o
   endpoint passa a Offline e o incidente é aberto, **Then** cada usuário elegível recebe uma
   mensagem de abertura contendo o nome do endpoint, o horário de início e o motivo da falha.
2. **Given** um incidente aberto, **When** o endpoint continua falhando por várias verificações,
   **Then** nenhuma nova mensagem de abertura é enviada para o mesmo incidente.
3. **Given** um endpoint que cai em duas ocasiões diferentes, **When** cada queda abre seu próprio
   incidente, **Then** cada incidente gera seu próprio aviso de abertura.
4. **Given** uma organização B com endpoints também offline, **When** o incidente da organização A
   é aberto, **Then** nenhum usuário da organização B recebe a mensagem.

---

### User Story 2 - Ser avisado quando o problema acaba (Priority: P1)

Quando o incidente termina porque o endpoint voltou a Online ou porque alguém o resolveu
manualmente, os mesmos usuários que foram avisados da queda recebem uma mensagem de resolução com a
duração total da indisponibilidade (e, na resolução manual, quem resolveu e que há uma descrição no incidente, sem o texto dela).

**Why this priority**: fecha o ciclo do aviso; sem ele o usuário continua achando que há problema
ou precisa abrir o sistema para confirmar.

**Independent Test**: com um incidente aberto e avisado, religar o destino (ou resolver
manualmente) e conferir que os usuários avisados recebem uma única mensagem de resolução com a
duração correta.

**Acceptance Scenarios**:

1. **Given** um incidente aberto cujo aviso de abertura foi enviado, **When** o endpoint volta a
   Online, **Then** os usuários avisados recebem uma mensagem de resolução com a duração total.
2. **Given** um incidente aberto, **When** um usuário o resolve manualmente com uma descrição,
   **Then** os usuários avisados recebem a mensagem de resolução informando que foi manual, por
   quem e que há uma descrição no incidente, sem o texto dela.
3. **Given** um incidente encerrado por reativação ou por exclusão do endpoint (ação deliberada do
   usuário), **When** o incidente é encerrado, **Then** nenhuma mensagem de resolução é enviada.
4. **Given** um usuário que não recebeu o aviso de abertura (preferência desligada, sem número ou envio de abertura falho),
   **When** o incidente é resolvido, **Then** ele também não recebe o aviso de resolução.

---

### User Story 3 - Escolher quais avisos receber (Priority: P2)

Cada usuário decide se quer receber avisos de incidentes e pode silenciar endpoints específicos
(por exemplo, um ambiente de testes barulhento), sem afetar os demais usuários da organização.

**Why this priority**: evita que os avisos virem ruído e sejam ignorados; é secundário porque o
padrão (receber tudo) já entrega o valor principal.

**Independent Test**: desligar os avisos para um usuário, silenciar um endpoint para outro e
derrubar ambos os endpoints; conferir quem recebeu o quê.

**Acceptance Scenarios**:

1. **Given** um usuário com os avisos de incidentes desligados, **When** um incidente abre ou
   fecha, **Then** ele não recebe mensagens, e os demais usuários recebem normalmente.
2. **Given** um usuário que silenciou o endpoint X, **When** um incidente de X abre ou fecha,
   **Then** ele não recebe mensagens de X, mas continua recebendo as dos outros endpoints.
3. **Given** um usuário novo, **When** ele ainda não alterou nada, **Then** os avisos estão ligados
   e nenhum endpoint está silenciado.
4. **Given** um usuário que muda a preferência no meio de um incidente aberto, **When** o incidente
   fecha, **Then** a mensagem de resolução só é enviada se ele recebeu o aviso de abertura.
5. **Given** um usuário que tenta alterar a preferência de outro usuário ou de outra organização,
   **When** envia o pedido, **Then** a alteração é recusada.

---

### User Story 4 - Envio confiável que não atrapalha o monitoramento (Priority: P2)

Os avisos chegam mesmo que o serviço de WhatsApp esteja instável por alguns instantes (o sistema
tenta de novo algumas vezes), nunca chegam duplicados (inclusive após reinício do sistema ou com
mais de uma instância rodando) e uma falha no envio nunca atrasa nem derruba as verificações e o
registro de incidentes.

**Why this priority**: um alerta perdido ou duplicado destrói a confiança no produto, e o canal de
envio é externo e falível.

**Independent Test**: simular o serviço de WhatsApp indisponível e depois restabelecido, reiniciar
o sistema entre a abertura do incidente e o envio, e rodar duas instâncias; conferir uma única
mensagem por usuário e incidentes sempre registrados.

**Acceptance Scenarios**:

1. **Given** o serviço de WhatsApp indisponível quando o incidente abre, **When** ele volta dentro
   da janela de novas tentativas, **Then** a mensagem é entregue uma única vez.
2. **Given** o serviço indisponível por mais de 15 minutos (a janela de novas tentativas), **When** a janela termina,
   **Then** o envio é marcado como falho (com o motivo resumido) e não é mais tentado.
3. **Given** um reinício do sistema com avisos ainda pendentes, **When** ele volta, **Then** os
   avisos pendentes são enviados sem duplicar os já enviados.
4. **Given** duas instâncias do sistema ativas, **When** um incidente abre, **Then** cada usuário
   recebe uma única mensagem.
5. **Given** o serviço de WhatsApp fora do ar, **When** endpoints são verificados e incidentes
   abrem e fecham, **Then** as verificações e os incidentes continuam sendo registrados no tempo
   normal.
6. **Given** um aviso de abertura ainda pendente (não enviado) quando o incidente já foi
   encerrado, **When** o envio seria feito, **Then** o sistema envia apenas a resolução, ou nada
   se o aviso de abertura nunca chegou a sair, sem mandar uma queda que já acabou como se
   estivesse em andamento.

---

### User Story 5 - Consultar os avisos enviados de um incidente (Priority: P3)

Na tela de detalhes do incidente, o usuário vê para quem os avisos foram enviados, quando e com
qual resultado (enviado, pendente, falhou), para entender por que alguém diz não ter sido avisado.

**Why this priority**: ajuda no suporte e na confiança no sistema, mas não é necessário para que os
avisos cheguem.

**Independent Test**: abrir e fechar um incidente com um envio que falhou e conferir que o
histórico mostra cada destinatário, tipo de aviso, horário e resultado.

**Acceptance Scenarios**:

1. **Given** um incidente com avisos enviados, **When** o usuário abre o incidente, **Then** vê a
   lista de avisos com destinatário (nome), tipo (abertura ou resolução), horário e resultado.
2. **Given** um envio que falhou, **When** o usuário vê o histórico, **Then** o resultado é "falhou"
   com o motivo resumido, sem expor número completo, links ou credenciais.
3. **Given** um usuário de outra organização, **When** tenta ver os avisos de um incidente alheio,
   **Then** recebe o mesmo "não encontrado" de um incidente inexistente.

---

### Edge Cases

- Usuário sem número de WhatsApp válido ou com número rejeitado pelo serviço: o aviso é marcado
  como falho para ele e os demais usuários não são afetados.
- Organização com muitos usuários: todos os avisos saem sem atrasar uns aos outros além do
  esperado e sem estourar limites do serviço de envio.
- Incidente aberto e fechado em poucos instantes: o usuário recebe abertura e resolução em ordem,
  nunca a resolução antes da abertura.
- Endpoint que oscila (cai e volta repetidamente): cada incidente gera seus avisos; não há
  agrupamento nem silenciamento automático nesta entrega.
- Endpoint desativado com incidente aberto: não há aviso de pausa; o aviso de resolução só sai se
  o incidente for resolvido (automática ou manualmente), nunca no encerramento por reativação ou
  exclusão.
- Usuário removido ou com o número alterado entre a abertura e a resolução: a resolução vai
  apenas para quem recebeu a abertura, usando o número atual se o usuário ainda existir e,
  caso contrário, não é enviada.
- Nome de endpoint ou motivo da falha com caracteres especiais, quebras de linha ou
  texto muito longo: a mensagem é montada como texto simples, truncada a um tamanho seguro e sem
  quebrar o envio.
- Serviço de WhatsApp desativado ou não configurado no ambiente (desenvolvimento): os avisos são
  registrados como "não enviados" sem tentar novamente indefinidamente e sem erro para o usuário.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Quando um incidente é aberto, o sistema MUST enviar uma mensagem de abertura por
  WhatsApp a cada usuário elegível da organização do endpoint (usuário com número válido, avisos
  ligados e endpoint não silenciado por ele).
- **FR-002**: A mensagem de abertura MUST conter o nome do endpoint, o horário de início do
  incidente e o motivo resumido da falha, e MUST NOT conter a URL do endpoint, credenciais ou
  tokens.
- **FR-003**: O sistema MUST enviar no máximo uma mensagem de abertura por usuário e por incidente,
  inclusive em caso de reinício, novas tentativas e execução com mais de uma instância.
- **FR-004**: Quando um incidente é encerrado por recuperação automática ou por resolução manual,
  o sistema MUST enviar uma mensagem de resolução apenas aos usuários cuja mensagem de abertura desse incidente foi enviada com sucesso; quem teve a
  abertura falha, pendente ou não enviada MUST NOT receber a resolução.
- **FR-005**: A mensagem de resolução MUST informar o nome do endpoint e a duração total; na
  resolução manual MUST informar também quem resolveu e que o incidente tem descrição, e MUST NOT incluir o
  texto da descrição.
- **FR-006**: O sistema MUST NOT enviar mensagem de resolução quando o incidente é encerrado por
  reativação ou por exclusão do endpoint.
- **FR-007**: O sistema MUST NOT enviar mensagem de abertura para um incidente que já foi encerrado
  antes do envio; nesse caso, o envio de abertura pendente é cancelado e nenhuma resolução é
  enviada para ele.
- **FR-008**: Cada usuário MUST poder ligar ou desligar o recebimento de avisos de incidentes
  (padrão: ligado) e silenciar ou reativar endpoints individualmente (padrão: nenhum silenciado).
- **FR-009**: Uma alteração de preferência MUST valer para os avisos futuros e MUST NOT alterar
  avisos de abertura já enviados; a resolução segue o que foi enviado na abertura (FR-004).
- **FR-010**: Um usuário MUST poder ler e alterar apenas as próprias preferências, e as
  preferências de endpoint MUST se referir somente a endpoints da própria organização.
- **FR-011**: Quando o envio falha de forma temporária, o sistema MUST tentar novamente algumas
  vezes, com intervalos crescentes, dentro de uma janela de 15 minutos contada a partir da criação do aviso, e MUST marcar o envio
  como falho ao esgotá-la, registrando um motivo resumido.
- **FR-012**: Falhas ou lentidão no envio MUST NOT atrasar as verificações, a abertura e o
  encerramento de incidentes nem alterar seu resultado.
- **FR-013**: O sistema MUST registrar cada aviso (incidente, destinatário, tipo, situação, horário
  e motivo resumido de falha), com as situações pendente, enviado, falhou e não enviado
  (serviço desativado ou usuário sem número válido).
- **FR-014**: O sistema MUST permitir consultar os avisos de um incidente, com destinatário
  (nome), tipo, horário e situação, restrito à organização do usuário; um incidente de outra
  organização MUST retornar o mesmo "não encontrado" de um inexistente.
- **FR-015**: Os registros de aviso e os logs MUST NOT conter o número de WhatsApp completo, o
  texto da descrição do incidente, credenciais, links ou tokens; o número aparece
  apenas mascarado.
- **FR-016**: As mensagens MUST ser texto simples em português, com nome e motivo
  truncados a um tamanho seguro e sem interpretar marcação.
- **FR-017**: Todo acesso a preferências, avisos e destinatários MUST ser restrito à organização do
  usuário autenticado.
- **FR-018**: Os registros de aviso MUST ser mantidos enquanto o incidente correspondente existir
  (sem limpeza própria nesta entrega).
- **FR-019**: O ambiente MUST permitir desativar o envio real (desenvolvimento e testes), caso em
  que os avisos são registrados como "não enviados" sem tentativas de rede.

### Key Entities *(include if feature involves data)*

- **Preferência de notificação do usuário**: indica se o usuário quer receber avisos de incidentes
  (padrão: sim) e quais endpoints ele silenciou. Pertence a um usuário e a uma organização.
- **Aviso (notificação enviada)**: uma mensagem sobre um incidente para um usuário. Tem tipo
  (abertura ou resolução), situação (pendente, enviado, falhou, não enviado), horários de criação
  e envio, número de tentativas e motivo resumido de falha. Um aviso de cada tipo por incidente e
  por usuário, no máximo.
- **Incidente** (existente, spec 004): gatilho dos avisos; seu encerramento define se há aviso de
  resolução.
- **Usuário** (existente, spec 002): destinatário; fornece nome e número de WhatsApp.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Em condições normais, 95% dos avisos de abertura são entregues ao serviço de
  WhatsApp em até 60 segundos após o incidente ser aberto.
- **SC-002**: Em uma bateria de testes com reinício do sistema, duas instâncias simultâneas e novas
  tentativas, 0 usuários recebem mais de um aviso do mesmo tipo para o mesmo incidente.
- **SC-003**: Com o serviço de WhatsApp totalmente indisponível, 100% das verificações e dos
  incidentes continuam sendo registrados, e o tempo do ciclo de verificação não aumenta mais que
  5% em relação ao normal.
- **SC-004**: Se o serviço voltar dentro da janela de novas tentativas, 100% dos avisos pendentes
  são entregues; ao esgotar a janela, 100% aparecem como "falhou" no histórico.
- **SC-005**: 100% dos usuários com avisos desligados ou com o endpoint silenciado não recebem
  mensagens daquele incidente, e 0 usuários de outras organizações recebem ou consultam avisos
  alheios.
- **SC-006**: Um usuário consegue desligar os avisos ou silenciar um endpoint em até 3 interações
  a partir da tela principal.
- **SC-007**: Em auditoria de registros e logs, 0 ocorrências de número completo, URL do endpoint,
  credencial ou token.
- **SC-008**: Para 1.000 usuários elegíveis em uma organização, todos os avisos de um incidente
  são processados (enviados ou marcados com resultado) em até 5 minutos.

## Assumptions

- O WhatsApp é o único canal desta entrega; e-mail, SMS e outros canais ficam para uma feature
  futura.
- O envio usa a mesma integração de WhatsApp já prevista na feature 002 (recuperação de senha); a
  validação de entrega real dessa integração (tarefa T066 da 002) deve estar concluída antes de
  liberar esta feature, mas o desenvolvimento e os testes usam um envio simulado.
- Todos os usuários da organização são destinatários em potencial; não há papéis ou perfis de
  permissão diferenciados nesta entrega.
- Os gatilhos são apenas a abertura e a resolução (automática ou manual) de incidentes; não há aviso
  para pausa, reativação, exclusão nem para falhas isoladas abaixo do limite que abre incidente.
- Não há agrupamento, resumo periódico nem silenciamento automático de endpoints que oscilam;
  cada incidente gera seus avisos.
- Os avisos ficam restritos ao número de WhatsApp já cadastrado no usuário; a verificação de que o
  número realmente tem WhatsApp é feita pelo serviço de envio e aparece como falha quando recusado.
- Preferências configuráveis: ligar/desligar globalmente e silenciar endpoints; horários de
  silêncio e preferências por grupo ficam para o futuro.
- O idioma de todas as mensagens e telas é o português do Brasil.
- Dependências existentes: incidentes (004), usuários e organizações (002) e monitoramento (003).
