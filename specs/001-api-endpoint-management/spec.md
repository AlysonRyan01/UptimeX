# Feature Specification: Cadastro e Gerenciamento de APIs

**Feature Branch**: `001-api-endpoint-management`

**Created**: 2026-12-22

**Status**: Draft

**Input**: User description: "Cadastro e gerenciamento de APIs (endpoints, intervalos, timeout, códigos esperados, grupos)"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cadastrar e consultar endpoints monitorados (Priority: P1)

Um usuário autenticado cadastra um endpoint informando nome, URL, método HTTP, intervalo de
monitoramento, timeout máximo, códigos HTTP esperados e, opcionalmente, um grupo. Em seguida,
visualiza o endpoint na sua lista e nos detalhes, com todas as configurações aplicadas.

**Why this priority**: Sem o cadastro e a consulta de endpoints não existe configuração base para
nenhum monitoramento futuro; esta história entrega o MVP mínimo do produto.

**Independent Test**: Pode ser testada criando um endpoint com configuração padrão e outro com
configuração personalizada, conferindo na lista e nos detalhes os valores persistidos e as
mensagens de validação exibidas para entradas inválidas.

**Acceptance Scenarios**:

1. **Given** um usuário autenticado sem endpoints cadastrados, **When** ele informa nome, URL
   válida, método HTTP, intervalo, timeout e códigos esperados válidos e confirma o cadastro,
   **Then** o endpoint é criado ativo, aparece na lista do usuário e seus detalhes exibem exatamente
   os valores informados.
2. **Given** um usuário autenticado cadastrando um endpoint, **When** ele omite nome, URL, método,
   intervalo, timeout ou códigos esperados, **Then** o sistema rejeita o cadastro com mensagens
   claras por campo e não cria nenhum registro parcial.
3. **Given** um usuário autenticado, **When** ele cadastra um endpoint apenas com os campos
   obrigatórios e aceita os padrões, **Then** o sistema aplica intervalo de 5 minutos, timeout de
   30 segundos, código esperado 200 e monitoramento ativo.
4. **Given** um usuário autenticado com endpoints cadastrados, **When** ele consulta a lista, a
   busca e os filtros por grupo e estado, **Then** o sistema exibe apenas os endpoints
   correspondentes, de forma paginada e ordenada por nome.

---

### User Story 2 - Editar, ativar, desativar e excluir endpoints (Priority: P2)

O usuário atualiza a configuração de um endpoint existente, pausa ou retoma seu monitoramento sem
excluí-lo e exclui definitivamente endpoints que não deseja mais acompanhar.

**Why this priority**: O ciclo de vida completo evita cadastros duplicados ou obsoletos e permite
controlar quais endpoints devem ser monitorados.

**Independent Test**: Pode ser testada editando um endpoint, alternando seu estado ativo/inativo,
excluindo-o com confirmação e verificando que as alterações são refletidas na lista e nos detalhes
e que os dados de outros endpoints permanecem inalterados.

**Acceptance Scenarios**:

1. **Given** um endpoint existente do usuário, **When** ele altera URL, método, intervalo, timeout,
   códigos esperados, nome ou grupo com valores válidos, **Then** as alterações são salvas e
   exibidas imediatamente na lista e nos detalhes.
2. **Given** um endpoint existente, **When** o usuário tenta salvar uma edição inválida, **Then** o
   sistema rejeita a alteração, preserva a configuração anterior e informa os campos inválidos.
3. **Given** um endpoint ativo, **When** o usuário desativa seu monitoramento, **Then** o endpoint
   permanece visível e editável, marcado como inativo, e deixa de ser elegível para execução de
   verificações futuras; ao reativá-lo, volta a ser elegível.
4. **Given** um endpoint existente, **When** o usuário solicita sua exclusão e confirma a ação,
   **Then** o endpoint deixa de aparecer em listas, contagens e filtros e não é mais elegível para
   monitoramento.
5. **Given** um usuário tentando excluir um endpoint, **When** ele cancela a confirmação, **Then**
   o endpoint permanece inalterado.

---

### User Story 3 - Organizar endpoints por grupos (Priority: P3)

O usuário cria grupos (projetos) para organizar seus endpoints, atribui ou move endpoints entre
grupos e filtra a listagem por grupo.

**Why this priority**: A organização por grupos melhora a gestão quando há muitos endpoints, mas o
cadastro e o gerenciamento básico já entregam valor sem ela.

**Independent Test**: Pode ser testada criando grupos, atribuindo e movendo um endpoint entre eles,
filtrando a lista por grupo e excluindo um grupo para confirmar que os endpoints continuam
existentes e passam a ficar sem grupo.

**Acceptance Scenarios**:

1. **Given** um usuário autenticado, **When** ele cria um grupo com nome válido, **Then** o grupo
   fica disponível para associação de endpoints e para filtro da lista.
2. **Given** um endpoint sem grupo e um grupo existente, **When** o usuário atribui o endpoint ao
   grupo, **Then** o endpoint passa a ser exibido naquele grupo e pode ser filtrado por ele.
3. **Given** um endpoint em um grupo, **When** o usuário o move para outro grupo ou o deixa sem
   grupo, **Then** o endpoint passa a pertencer somente ao novo destino e não aparece mais no filtro
   do grupo anterior.
4. **Given** um grupo contendo endpoints, **When** o usuário exclui o grupo e confirma, **Then** o
   grupo é removido e todos os seus endpoints permanecem cadastrados, sem grupo.
5. **Given** um usuário tentando criar ou renomear um grupo com nome já usado por ele,
   **Then** o sistema rejeita a operação com mensagem clara.

---

### Edge Cases

- URL vazia, com espaços, sem protocolo, com protocolo diferente de HTTP ou HTTPS, ou com formato
  inválido é rejeitada sem criar ou alterar o endpoint.
- Método HTTP fora da lista suportada (GET, POST, PUT, PATCH, DELETE, HEAD, OPTIONS) é rejeitado.
- Intervalo menor que 30 segundos, maior que 24 horas ou não inteiro é rejeitado.
- Timeout menor que 1 segundo, maior que 120 segundos ou maior que o intervalo configurado é
  rejeitado.
- Lista de códigos esperados vazia, com valores fora de 100–599, não numéricos ou duplicados é
  rejeitada.
- Nome de endpoint ou grupo vazio, composto apenas por espaços ou acima do limite de caracteres é
  rejeitado.
- Dois endpoints do mesmo usuário podem usar a mesma URL com configurações diferentes.
- Endpoint inativo permanece visível e editável, mas não deve ser considerado elegível para
  monitoramento enquanto estiver inativo.
- Exclusão de endpoint ou grupo exige confirmação explícita; cancelar mantém os dados intactos.
- Exclusão de grupo nunca exclui endpoints; eles ficam sem grupo.
- Tentativa de visualizar, editar ou excluir endpoint ou grupo de outro usuário ou organização é
  negada sem revelar se o recurso existe.
- Lista vazia, busca sem resultados e filtro por grupo sem resultados exibem estado vazio claro,
  sem erro.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema MUST permitir que usuários autenticados cadastrem endpoints com nome, URL,
  método HTTP, intervalo de monitoramento, timeout máximo, códigos HTTP esperados, estado ativo e
  grupo opcional.
- **FR-002**: O nome do endpoint MUST ser obrigatório, ter de 1 a 100 caracteres após remoção de
  espaços nas extremidades e identificar o endpoint na interface.
- **FR-003**: A URL MUST ser obrigatória, absoluta, usar apenas HTTP ou HTTPS e ter no máximo 2048
  caracteres; URLs inválidas MUST ser rejeitadas com mensagem por campo.
- **FR-004**: O método HTTP MUST ser obrigatório e restrito a GET, POST, PUT, PATCH, DELETE, HEAD ou
  OPTIONS.
- **FR-005**: O intervalo de monitoramento MUST ser um número inteiro de segundos entre 30 e 86.400
  (24 horas), com padrão de 300 segundos (5 minutos).
- **FR-006**: O timeout máximo MUST ser um número inteiro de segundos entre 1 e 120, com padrão de
  30 segundos, e MUST NOT ser maior que o intervalo de monitoramento configurado.
- **FR-007**: Os códigos HTTP esperados MUST ser uma lista não vazia de códigos únicos entre 100 e
  599, com padrão `[200]`.
- **FR-008**: O sistema MUST criar endpoints com monitoramento ativo por padrão, salvo indicação
  explícita em contrário.
- **FR-009**: O sistema MUST permitir ativar e desativar o monitoramento de um endpoint sem excluí-lo;
  o estado MUST ser persistido, exibido na lista e nos detalhes, e endpoints inativos MUST ficar
  inelegíveis para execução de verificações futuras.
- **FR-010**: O sistema MUST permitir editar todos os campos configuráveis de um endpoint,
  reaplicando as mesmas validações do cadastro e preservando a configuração anterior quando a
  edição for inválida.
- **FR-011**: O sistema MUST permitir excluir um endpoint somente após confirmação explícita do
  usuário; endpoints excluídos MUST desaparecer de listas, buscas, filtros e contagens e MUST ficar
  inelegíveis para monitoramento.
- **FR-012**: A exclusão de um endpoint MUST preservar registros históricos de verificações e
  incidentes já gerados, quando existirem; o endpoint excluído MUST permanecer identificável nesses
  históricos como removido.
- **FR-013**: O sistema MUST listar os endpoints do usuário autenticado com nome, URL, método,
  estado ativo/inativo e grupo, ordenados por nome em ordem ascendente, com paginação de 20 itens
  por padrão e tamanho máximo de página de 100 itens.
- **FR-014**: O sistema MUST permitir buscar endpoints por nome ou URL e filtrar a lista por grupo,
  incluindo a opção "sem grupo", e por estado ativo/inativo.
- **FR-015**: O sistema MUST permitir visualizar os detalhes de um endpoint com todos os campos
  configuráveis e permitir iniciar edição, ativação/desativação ou exclusão a partir dele.
- **FR-016**: O sistema MUST permitir criar, renomear e excluir grupos (projetos) com nome
  obrigatório de 1 a 80 caracteres e descrição opcional de até 255 caracteres.
- **FR-017**: O nome do grupo MUST ser único por usuário/organização, sem diferenciar maiúsculas de
  minúsculas, e MUST ser normalizado removendo espaços nas extremidades.
- **FR-018**: Cada endpoint MUST pertencer a no máximo um grupo e PODE ficar sem grupo; o usuário
  MUST poder atribuir, mover ou remover o vínculo de um endpoint com um grupo.
- **FR-019**: Excluir um grupo MUST remover apenas o grupo e preservar todos os endpoints associados,
  deixando-os sem grupo.
- **FR-020**: O sistema MUST permitir filtrar endpoints por grupo, incluindo endpoints sem grupo, e
  exibir contagem de endpoints por grupo na visão de grupos.
- **FR-021**: Todos os endpoints e grupos MUST ser isolados por usuário ou organização autenticada no
  servidor; nenhuma consulta, alteração ou exclusão pode acessar dados de outro escopo.
- **FR-022**: Tentativas de acessar, editar ou excluir endpoint ou grupo de outro usuário ou
  organização MUST ser negadas sem revelar a existência do recurso.
- **FR-023**: Operações de criação e atualização MUST ser atômicas: se qualquer campo for inválido,
  nenhuma alteração parcial MUST ser persistida.
- **FR-024**: Mensagens de erro de validação MUST identificar o campo inválido e a regra violada em
  linguagem clara para o usuário.

### Key Entities *(include if feature involves data)*

- **Endpoint**: Representa uma API a ser monitorada. Possui identificador interno, escopo do
  usuário/organização, nome, URL, método HTTP, intervalo em segundos, timeout em segundos, conjunto
  de códigos HTTP esperados, indicador de monitoramento ativo, grupo opcional e datas de criação e
  atualização.
- **Grupo (Projeto)**: Representa uma organização lógica dos endpoints de um usuário/organização.
  Possui identificador interno, escopo do usuário/organização, nome único no escopo, descrição
  opcional e datas de criação e atualização. Contém zero ou mais endpoints.
- **Escopo do Usuário/Organização**: Limite de propriedade e isolamento ao qual todo endpoint e
  grupo pertence; determina quais dados cada usuário autenticado pode consultar ou alterar.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um usuário consegue cadastrar um endpoint válido com a configuração padrão em menos
  de 1 minuto a partir da abertura do formulário.
- **SC-002**: 100% dos cadastros e edições com dados inválidos são rejeitados com indicação do campo
  e da regra violada, sem criar ou alterar registros parciais.
- **SC-003**: 100% das tentativas de visualizar, editar ou excluir endpoints ou grupos de outro
  usuário/organização são negadas, sem exposição de dados ou da existência do recurso.
- **SC-004**: Alterações de configuração, estado ativo e grupo são visíveis na lista e nos detalhes
  na próxima consulta do usuário, sem necessidade de recarregar manualmente a página.
- **SC-005**: Um usuário consegue criar um grupo, atribuir um endpoint a ele e localizar o endpoint
  pelo filtro do grupo em menos de 30 segundos.
- **SC-006**: Ao excluir um grupo com endpoints, 100% dos endpoints permanecem cadastrados e
  acessíveis como "sem grupo".
- **SC-007**: Usuários com até 1.000 endpoints conseguem localizar um endpoint específico por busca
  ou filtro e visualizar os primeiros resultados em menos de 5 segundos.

## Assumptions

- Autenticação, cadastro de usuários e gestão de organizações são entregues em funcionalidade
  separada; esta especificação assume que existe um usuário/organização autenticado disponível e
  aplica o isolamento de dados sobre esse escopo.
- A execução periódica das verificações, o cálculo de disponibilidade e latência, o dashboard, o
  histórico de verificações, os incidentes e as notificações estão fora do escopo desta entrega; o
  cadastro apenas persiste a configuração que será consumida por essas funcionalidades.
- Os valores padrão adotados são: intervalo de 5 minutos, timeout de 30 segundos, códigos esperados
  `[200]` e monitoramento ativo.
- O intervalo mínimo de 30 segundos e máximo de 24 horas, o timeout entre 1 e 120 segundos e o
  limite de timeout menor ou igual ao intervalo são considerados adequados para o MVP e podem ser
  revistos em especificações futuras.
- "Projeto" e "grupo" referem-se à mesma entidade; o agrupamento é de nível único, sem subgrupos.
- Um endpoint pertence a no máximo um grupo e pode existir sem grupo.
- A validação de URL é sintática (HTTP/HTTPS absoluta); restrições de rede, bloqueio de endereços
  privados ou proteção contra requisições a serviços internos pertencem à funcionalidade de execução
  das verificações.
- Cabeçalhos personalizados, corpo de requisição, credenciais de autenticação e parâmetros de
  consulta adicionais não fazem parte desta entrega.
- Múltiplos endpoints podem apontar para a mesma URL com configurações diferentes.
- A exclusão de endpoint preserva históricos futuros por auditoria, marcando o endpoint como
  removido; a política de retenção de dados será definida em funcionalidade própria.
- O idioma da interface e das mensagens de validação é o português do Brasil.
