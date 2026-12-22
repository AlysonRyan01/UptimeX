# Feature Specification: Autenticação e Gestão de Usuários/Organizações

**Feature Branch**: `002-authentication-and-tenancy`

**Created**: 2026-12-22

**Status**: Draft

**Input**: User description: "Autenticação e gestão de usuários/organizações no UptimeX: cadastro, login, logout, JWT com refresh tokens, recuperação de senha com token de uso único e expiração, hash forte de senhas, isolamento multi-tenant por organização e proteção de todos os recursos existentes. Incluir telas de login, cadastro e recuperação de senha no frontend e testes de isolamento entre tenants. Fora do escopo: monitoramento periódico, incidentes, notificações e dashboard."

## Clarifications

### Session 2026-12-22

- Q: O link de recuperação de senha deve ser enviado por e-mail real ou apenas disponibilizado em desenvolvimento/testes? → A: Envio real por WhatsApp (Evolution API); o e-mail continua sendo o identificador de login, mas o sistema nunca envia e-mails.
- Q: O número de WhatsApp deve ser obrigatório no cadastro ou opcional? → A: Obrigatório no cadastro, em formato internacional com validação de formato e sem confirmação do número.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Criar conta e entrar no sistema (Priority: P1)

Uma pessoa visitante cria uma conta informando nome, e-mail, número de WhatsApp e senha, o que também cria sua
organização. Em seguida, entra no sistema com e-mail e senha e passa a ver somente os endpoints e
grupos da sua organização. Sem autenticação, nenhuma tela ou recurso protegido é acessível.

**Why this priority**: Sem conta e login não existe usuário real nem organização; hoje o acesso
depende de um mecanismo exclusivo de desenvolvimento. Esta história entrega o MVP de acesso seguro
e viabiliza qualquer funcionalidade futura de monitoramento.

**Independent Test**: Pode ser testada cadastrando duas contas distintas, entrando com cada uma e
conferindo que cada usuário vê apenas os próprios endpoints e grupos, além de que o acesso sem
login é negado.

**Acceptance Scenarios**:

1. **Given** uma pessoa visitante, **When** ela informa nome, e-mail válido não cadastrado, número de
   WhatsApp válido e senha que atende à política de senhas e confirma o cadastro, **Then** a conta e a organização são
   criadas, a pessoa fica autenticada e é levada à lista de endpoints vazia.
2. **Given** uma pessoa visitante, **When** ela tenta se cadastrar com e-mail já utilizado, **Then**
   o sistema rejeita o cadastro com mensagem clara e não cria conta nem organização.
3. **Given** uma pessoa visitante, **When** ela envia o cadastro com campos ausentes, e-mail
   inválido ou senha fora da política, **Then** o sistema rejeita com mensagem por campo e não cria
   registros parciais.
4. **Given** um usuário com conta, **When** ele informa e-mail e senha corretos, **Then** é
   autenticado e acessa os recursos da sua organização.
5. **Given** um usuário com conta, **When** ele informa e-mail ou senha incorretos, **Then** o
   sistema nega o acesso com mensagem genérica que não revela se o e-mail existe.
6. **Given** uma pessoa sem autenticação, **When** ela tenta acessar qualquer tela ou recurso
   protegido, **Then** é negada e, no navegador, redirecionada para o login, retornando ao destino
   original após entrar.
7. **Given** vários logins consecutivos com senha incorreta para a mesma conta, **When** o limite
   de tentativas é atingido, **Then** novas tentativas são temporariamente bloqueadas, inclusive com
   a senha correta, até o fim do período de espera.

---

### User Story 2 - Manter a sessão e sair com segurança (Priority: P2)

O usuário autenticado permanece conectado sem precisar informar a senha a cada acesso curto, a
sessão é renovada de forma transparente e ele pode encerrá-la a qualquer momento, invalidando a
possibilidade de renovação.

**Why this priority**: Sessões renováveis dão boa experiência de uso, e o encerramento seguro é
exigência de segurança; mas o acesso básico já entrega valor sem elas.

**Independent Test**: Pode ser testada entrando, aguardando o vencimento da sessão curta,
confirmando renovação transparente, saindo e verificando que a renovação deixa de funcionar e que
reutilizar uma credencial de renovação já usada encerra a sessão.

**Acceptance Scenarios**:

1. **Given** um usuário autenticado cuja sessão de acesso expirou, **When** ele continua usando o
   sistema dentro do período de renovação, **Then** a sessão é renovada sem pedir a senha e a
   credencial de renovação anterior deixa de ser válida.
2. **Given** um usuário autenticado, **When** ele escolhe sair, **Then** a sessão é encerrada, a
   credencial de renovação é invalidada e o usuário volta ao login.
3. **Given** uma credencial de renovação já utilizada ou invalidada, **When** alguém tenta usá-la,
   **Then** a renovação é negada, todas as sessões daquela cadeia de renovação são encerradas e o
   usuário precisa entrar novamente.
4. **Given** uma credencial de renovação expirada, **When** ela é usada, **Then** a renovação é
   negada e o usuário é levado ao login.
5. **Given** um usuário autenticado em mais de um dispositivo, **When** ele sai em um dispositivo,
   **Then** apenas a sessão daquele dispositivo é encerrada.

---

### User Story 3 - Recuperar e redefinir a senha (Priority: P3)

Um usuário que esqueceu a senha solicita a recuperação informando seu e-mail, recebe no WhatsApp
cadastrado um link de uso único com validade limitada e define uma nova senha, que passa a valer imediatamente.

**Why this priority**: Evita bloqueio permanente de contas, mas depende de contas e login já
existentes.

**Independent Test**: Pode ser testada solicitando a recuperação, usando o link para redefinir a
senha, entrando com a nova senha, e confirmando que o mesmo link não funciona uma segunda vez nem
após expirar.

**Acceptance Scenarios**:

1. **Given** uma pessoa na tela de recuperação, **When** ela informa um e-mail, **Then** o sistema
   exibe sempre a mesma mensagem de confirmação, exista ou não conta com aquele e-mail.
2. **Given** um e-mail de conta existente, **When** a recuperação é solicitada, **Then** o usuário
   recebe, no número de WhatsApp cadastrado, uma mensagem com link de uso único e validade limitada.
   Nenhuma mensagem é enviada por e-mail.
3. **Given** um link de redefinição válido, **When** o usuário informa uma nova senha dentro da
   política, **Then** a senha é alterada, o link é consumido e todas as sessões existentes da conta
   são encerradas.
4. **Given** um link de redefinição já usado, expirado ou adulterado, **When** ele é utilizado,
   **Then** a redefinição é negada com mensagem clara e nenhuma senha é alterada.
5. **Given** uma nova solicitação de recuperação para a mesma conta, **When** ela é concluída,
   **Then** links emitidos anteriormente deixam de ser válidos.

---

### User Story 4 - Isolamento entre organizações dos recursos existentes (Priority: P1)

Todos os endpoints e grupos existentes passam a pertencer à organização do usuário autenticado, e
nenhum usuário consegue ver, alterar ou excluir dados de outra organização, mesmo conhecendo
identificadores.

**Why this priority**: O isolamento entre organizações é a regra de segurança crítica do produto e
precisa valer desde o primeiro acesso real, junto com o login.

**Independent Test**: Pode ser testada com duas organizações, cada uma com endpoints e grupos, e
tentando listar, consultar, editar, ativar/desativar e excluir os recursos da outra, esperando
negação sem revelar a existência do recurso.

**Acceptance Scenarios**:

1. **Given** dois usuários de organizações diferentes, **When** cada um lista seus endpoints e
   grupos, **Then** cada um vê somente os da própria organização.
2. **Given** um usuário que conhece o identificador de um endpoint ou grupo de outra organização,
   **When** ele tenta consultar, editar, ativar/desativar ou excluir, **Then** a operação é negada
   como se o recurso não existisse.
3. **Given** uma requisição que tente informar a organização por conta própria (corpo, parâmetros ou
   cabeçalhos), **When** processada, **Then** o sistema ignora essa informação e usa somente a
   organização da sessão autenticada.
4. **Given** o ambiente de produção, **When** alguém envia os cabeçalhos de identificação usados em
   desenvolvimento, **Then** eles não concedem nenhum acesso.
5. **Given** uma sessão cuja conta foi removida ou desativada, **When** o usuário tenta acessar
   recursos, **Then** o acesso é negado.

---

### Edge Cases

- E-mails são tratados sem diferenciar maiúsculas de minúsculas e sem espaços nas extremidades; dois
  cadastros que diferem só por caixa são considerados o mesmo e-mail.
- Senhas fora da política (mínimo de 10 caracteres, sem serem compostas apenas por espaços, com
  máximo de 128 caracteres) são rejeitadas com mensagem por campo.
- Mensagens de login e de recuperação de senha nunca revelam se um e-mail está cadastrado.
- Tentativas repetidas de login, cadastro e recuperação para o mesmo e-mail ou origem sofrem limite
  de frequência, com mensagem clara ao usuário.
- Sessão expirada durante o uso de uma tela com formulário preenchido: a renovação ocorre sem perder
  os dados; se a renovação falhar, o usuário é levado ao login.
- Duas renovações simultâneas com a mesma credencial: no máximo uma tem sucesso; a outra é negada
  sem encerrar a sessão do usuário legítimo quando se tratar de repetição imediata de curtíssimo
  intervalo da própria aplicação.
- Alteração de senha por redefinição encerra todas as sessões; o usuário precisa entrar novamente.
- Dados já existentes de desenvolvimento (endpoints e grupos criados com identificador de tenant
  fictício) não são migrados para contas reais.
- Acesso a recursos protegidos com credencial ausente, malformada, adulterada ou expirada é negado
  com resposta de não autenticado, distinta de acesso a recurso inexistente.
- Navegação direta pelo navegador a uma rota protegida sem sessão leva ao login; navegação ao login
  ou cadastro com sessão ativa leva à área autenticada.
- Senhas, credenciais de renovação, links de redefinição e tokens nunca aparecem em logs, mensagens
  de erro ou respostas além do estritamente necessário para o próprio fluxo.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema MUST permitir que uma pessoa visitante crie uma conta informando nome, e-mail,
  número de WhatsApp e senha, criando simultaneamente uma organização da qual ela é a única integrante nesta entrega.
- **FR-002**: O nome da pessoa MUST ter de 1 a 100 caracteres após remoção de espaços nas
  extremidades; o nome da organização MUST ser derivado do cadastro (padrão: nome da pessoa) com 1 a
  100 caracteres e MUST poder ser informado opcionalmente no cadastro.
- **FR-003**: O e-mail MUST ser obrigatório, ter formato válido, até 254 caracteres, ser normalizado
  (espaços removidos, sem diferenciar maiúsculas de minúsculas) e MUST ser único no sistema.
- **FR-004**: A senha MUST ter de 10 a 128 caracteres e não ser composta apenas por espaços; o
  sistema MUST rejeitar senhas fora da política com mensagem por campo em português do Brasil.
- **FR-005**: As senhas MUST ser armazenadas somente de forma protegida por algoritmo de hash forte
  com salt individual, de modo que a senha original nunca possa ser recuperada nem exibida.
- **FR-006**: O sistema MUST permitir login com e-mail e senha e MUST negar credenciais inválidas com
  mensagem genérica que não revele a existência da conta.
- **FR-007**: O sistema MUST limitar tentativas consecutivas de login malsucedidas por conta,
  bloqueando temporariamente novas tentativas (padrão: 5 falhas, bloqueio de 15 minutos) e MUST
  limitar a frequência de cadastro e solicitação de recuperação de senha por origem.
- **FR-008**: Após login ou cadastro bem-sucedido, o sistema MUST emitir uma credencial de acesso de
  curta duração (padrão: 15 minutos) e uma credencial de renovação de longa duração (padrão: 7
  dias), vinculadas ao usuário e à sua organização.
- **FR-009**: Cada uso de uma credencial de renovação MUST emitir um novo par de credenciais e
  invalidar a credencial de renovação usada (rotação).
- **FR-010**: O reuso de uma credencial de renovação já utilizada ou invalidada MUST ser negado e
  MUST encerrar todas as sessões derivadas da mesma cadeia de renovação.
- **FR-011**: O sistema MUST permitir logout invalidando a credencial de renovação da sessão atual,
  sem afetar sessões do mesmo usuário em outros dispositivos.
- **FR-012**: Credenciais de renovação MUST ser armazenadas apenas em forma que impeça sua
  reconstituição a partir do armazenamento, e MUST expirar conforme o período configurado.
- **FR-013**: O sistema MUST permitir solicitar a recuperação de senha informando o e-mail da conta;
  o link MUST ser enviado exclusivamente por mensagem de WhatsApp ao número cadastrado na conta, e o
  sistema MUST NOT enviar e-mails. A resposta ao solicitante MUST ser idêntica para e-mails
  cadastrados e não cadastrados e para falhas de entrega da mensagem; falhas de entrega MUST ser
  registradas e MUST NOT impedir que o usuário solicite novamente.
- **FR-027**: O número de WhatsApp MUST ser obrigatório no cadastro, informado em formato
  internacional (código do país e número, apenas dígitos após normalização, de 8 a 15 dígitos),
  normalizado antes de persistir e validado apenas quanto ao formato, sem confirmação por código.
  O número NÃO precisa ser único entre contas.
- **FR-014**: O link de redefinição de senha MUST ser de uso único, expirar em prazo curto (padrão:
  1 hora), ser armazenado apenas em forma que impeça sua reconstituição e ser invalidado por uma
  nova solicitação para a mesma conta.
- **FR-015**: A redefinição de senha bem-sucedida MUST consumir o link, aplicar a política de senha
  e encerrar todas as sessões ativas da conta.
- **FR-016**: Todos os recursos existentes (endpoints e grupos) e quaisquer recursos futuros MUST
  exigir autenticação válida; apenas cadastro, login, renovação, solicitação e conclusão de
  recuperação de senha e documentação pública da API MUST ser acessíveis sem autenticação.
- **FR-017**: A organização usada para isolar dados MUST ser sempre derivada da sessão autenticada
  no servidor, e MUST NOT ser aceita de corpo, parâmetros ou cabeçalhos da requisição.
- **FR-018**: Todo endpoint e grupo MUST pertencer à organização do usuário que o criou; consultas e
  mutações MUST ser restritas à organização da sessão, e acesso a recurso de outra organização MUST
  ser negado como recurso inexistente.
- **FR-019**: O mecanismo de identificação por cabeçalhos exclusivo de desenvolvimento MUST
  permanecer restrito ao ambiente de desenvolvimento e MUST NOT conceder acesso em produção; a
  aplicação MUST se recusar a iniciar se ele estiver habilitado fora do desenvolvimento.
- **FR-020**: O sistema MUST fornecer, no navegador, telas de cadastro, login, solicitação de
  recuperação de senha e redefinição de senha, com validação por campo e mensagens em português do
  Brasil.
- **FR-021**: O navegador MUST proteger todas as rotas autenticadas: sem sessão válida, redirecionar
  ao login e, após entrar, retornar ao destino solicitado; com sessão ativa, redirecionar login e
  cadastro à área autenticada.
- **FR-022**: O navegador MUST renovar a sessão de forma transparente quando a credencial de acesso
  expirar, repetindo a ação interrompida, e MUST levar ao login quando a renovação falhar.
- **FR-023**: A interface MUST exibir o usuário autenticado e oferecer a ação de sair em todas as
  telas autenticadas.
- **FR-024**: O sistema MUST usar o mesmo formato de erro padronizado já adotado pela API: validação
  com erros por campo, não autenticado, recurso não encontrado e conflito com código estável.
- **FR-025**: O sistema MUST registrar eventos de segurança (cadastro, login com sucesso e falha,
  bloqueio, logout, renovação negada, solicitação e conclusão de recuperação de senha) com
  identificador de correlação e sem registrar senhas, credenciais ou links.
- **FR-026**: A documentação pública da API MUST descrever todos os novos fluxos e o esquema de
  autenticação exigido pelos recursos protegidos.

### Key Entities *(include if feature involves data)*

- **Usuário**: Pessoa com acesso ao sistema. Possui identificador interno, nome, e-mail único
  normalizado (identificador de login), número de WhatsApp normalizado (canal de recuperação de
  senha), senha protegida por hash, organização à qual pertence, estado da conta, contador de
  falhas de login e bloqueio temporário, e datas de criação e atualização.
- **Organização**: Limite de propriedade e isolamento dos dados. Possui identificador interno, nome
  e datas de criação e atualização. Nesta entrega possui exatamente um usuário; o identificador da
  organização é o escopo usado por endpoints e grupos existentes.
- **Sessão (credencial de renovação)**: Representa um login em um dispositivo. Possui usuário
  dono, cadeia de renovação, validade, estado (ativa, usada, invalidada) e datas de emissão e uso;
  o conteúdo da credencial nunca é guardado de forma recuperável.
- **Solicitação de redefinição de senha**: Possui usuário, validade, estado (pendente, consumida,
  invalidada) e data de emissão; o conteúdo do link nunca é guardado de forma recuperável.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Uma pessoa visitante consegue criar a conta e chegar à lista de endpoints autenticada
  em menos de 2 minutos.
- **SC-002**: Um usuário com conta consegue entrar em menos de 30 segundos a partir da abertura da
  tela de login.
- **SC-003**: 100% das tentativas de acessar, editar ou excluir endpoints ou grupos de outra
  organização são negadas, sem expor dados nem a existência do recurso.
- **SC-004**: 100% dos recursos protegidos negam acesso quando não há sessão válida.
- **SC-005**: Em 100% dos casos, uma credencial de renovação usada, invalidada ou expirada não
  permite obter novo acesso, e o logout impede a renovação imediatamente.
- **SC-006**: Em 100% dos casos, um link de redefinição já usado, substituído ou expirado não altera
  a senha da conta.
- **SC-007**: Nenhum dado de senha, credencial ou link de recuperação é visível em registros do
  sistema, mensagens de erro ou armazenamento, em 100% das verificações realizadas.
- **SC-008**: Em uso normal, 95% das renovações de sessão ocorrem sem que o usuário perceba
  interrupção ou precise informar a senha novamente.
- **SC-009**: A mensagem exibida ao entrar com credenciais inválidas e ao solicitar recuperação de
  senha é indistinguível entre e-mails existentes e inexistentes.

## Assumptions

- Cada cadastro cria uma nova organização com um único usuário; convites, múltiplos usuários por
  organização, papéis e permissões diferenciadas ficam para funcionalidade futura. O modelo já
  associa usuário a organização para permitir essa evolução sem alterar o isolamento.
- O identificador da organização passa a ser o escopo (tenant) usado por endpoints e grupos; o
  isolamento já existente por escopo é preservado e agora alimentado por sessões reais.
- Dados criados durante o desenvolvimento com identificadores fictícios não precisam ser migrados.
- A confirmação de e-mail no cadastro não é exigida nesta entrega; a conta é utilizável
  imediatamente. Autenticação social (Google, GitHub etc.), autenticação em dois fatores, edição de
  perfil, troca de senha estando logado, exclusão de conta e administração de usuários estão fora do
  escopo.
- O projeto não envia e-mails; o e-mail é apenas identificador de login. A mensagem de recuperação
  de senha é enviada por WhatsApp via Evolution API, e em desenvolvimento e testes a mensagem com o
  link fica disponível sem envio externo. Este é o único uso de mensagens nesta entrega; demais
  notificações continuam fora do escopo.
- Quem perder acesso ao número de WhatsApp cadastrado não consegue recuperar a senha por conta
  própria; a troca de número e o suporte a esse caso ficam para funcionalidade futura.
- Os prazos e limites (acesso 15 min, renovação 7 dias, redefinição 1 hora, 5 falhas e bloqueio de
  15 min, senha de 10 a 128 caracteres) são padrões considerados adequados para o MVP e configuráveis
  sem alteração de comportamento.
- Monitoramento periódico, incidentes, notificações e dashboard estão fora do escopo desta entrega.
- O idioma da interface e das mensagens é o português do Brasil.
- A API existente já isola dados por organização e responde com formato de erro padronizado; esta
  funcionalidade fornece a identidade real que alimenta esse isolamento e mantém esses contratos.
