# Research: Cadastro e Gerenciamento de APIs

**Feature**: `001-api-endpoint-management` | **Date**: 2026-12-22

## Decision: Runtime e versões

- **Decision**: Backend em .NET 10 (LTS) com C# 14, ASP.NET Core Web API com controllers e EF Core
  10 com provedor Npgsql. Frontend em React + TypeScript com Vite, Node.js 22 LTS.
- **Rationale**: .NET 10 é a versão LTS atual disponível no ambiente (`dotnet 10.0.400`) e atende à
  constituição. Controllers mantêm a camada API fina e explícita, enquanto o frontend usa o
  toolchain padrão do ecossistema React.
- **Alternatives considered**: Minimal APIs (menos cerimônia, porém controllers deixam a tradução
  HTTP e a documentação Swagger mais explícitas para a equipe); .NET 8 (fora do período de suporte
  LTS em 2026); Next.js (SSR não é necessário para um painel SaaS autenticado e adicionaria
  complexidade sem benefício neste escopo).

## Decision: Camadas e padrão de casos de uso sem MediatR

- **Decision**: Domain contém entidades com invariantes e interfaces de repositório; Application
  contém um handler por caso de uso, validadores FluentValidation e DTOs; Infrastructure implementa
  persistência EF Core; API contém controllers, contratos HTTP, autenticação e middleware de erro.
  Não usar MediatR; cada handler é uma classe injetada diretamente no controller.
- **Rationale**: satisfaz a direção de dependências da constituição com menos dependências e sem
  custo de licenciamento de bibliotecas de mediação. Handlers explícitos são simples de testar e
  localizar.
- **Alternatives considered**: MediatR (pipeline de validação conveniente, mas dependência extra e
  mudanças de licenciamento recentes); serviços genéricos por entidade (escondem regras de caso de
  uso e dificultam validações específicas como timeout ≤ intervalo).

## Decision: Result pattern no backend para fluxos esperados

- **Decision**: adotar um Result pattern próprio, sem biblioteca externa, com `Result`,
  `Result<T>`, `Error` e `ErrorType` (`Validation`, `NotFound`, `Conflict`) em
  `UptimeX.Domain/Common`. Entidades de Domain expõem fábricas e mutações que retornam
  `Result<Entity>`/`Result` (`Endpoint.Create`, `Endpoint.Update`, `Endpoint.SetActive`,
  `Endpoint.SoftDelete`, `EndpointGroup.Create`, `EndpointGroup.Update`), sem alterar estado quando
  falham. Handlers de Application retornam `Result<T>`/`Result` em todos os casos de uso. Erros de
  FluentValidation são convertidos por `ValidationResultExtensions` em `Error.Validation` com mapa
  `errors` por campo. Controllers finos chamam `ResultHttpExtensions.ToActionResult`, mapeando
  `Validation` → 400 ProblemDetails, `NotFound` → 404 genérico (inclui recurso de outro tenant) e
  `Conflict` → 409 com `code`. Exceções não são usadas para validação, ausência ou conflito; apenas
  falhas inesperadas de infraestrutura chegam ao `ExceptionHandlingMiddleware`, que registra com
  Serilog e responde 500 ProblemDetails genérico com `traceId`.
- **Rationale**: torna explícito no tipo de retorno que toda operação pode falhar de forma
  esperada, força o tratamento dos erros em cada camada, elimina exceções como controle de fluxo,
  mantém o contrato ProblemDetails consistente e simplifica testes unitários dos handlers
  (`IsFailure`/`Error.Type`). A localização em Domain/Common permite que Domain e Application
  compartilhem o mesmo contrato sem dependência invertida e sem pacote externo.
- **Alternatives considered**: exceções `DomainException`/`ValidationException` capturadas por
  middleware (abordagem anterior descartada pelo pedido explícito de Result pattern; além de tornar
  o fluxo de erro implícito e custoso); bibliotecas FluentResults ou LanguageExt.Core (adicionam
  dependência e modelo de erro próprio para uma superfície pequena); Result apenas em Application
  mantendo exceções no Domain (mistura dois estilos de tratamento e obriga a capturar exceções para
  converter em Result).

## Decision: Simplicidade e mínimo de abstrações

- **Decision**: manter o backend e o frontend o mais simples possível, com o mínimo de abstrações
  que ainda cumpra a constituição. No backend, o projeto folha `UptimeX.Shared` (sem dependências)
  concentra apenas primitivos transversais usados por mais de uma camada, como `PagedResult<T>`,
  evitando que Domain referencie Application; interfaces restritas aos repositórios específicos,
  `IUnitOfWork` simples (apenas `SaveChangesAsync` para confirmar a unidade de trabalho) e
  `ICurrentUser`; handlers, validadores e entidades concretos e `sealed`; sem MediatR, AutoMapper,
  repositório genérico, Specification pattern, eventos de domínio, pipeline behaviors, decorators ou
  cache. Repositórios específicos consultam/rastreiam agregados e os handlers confirmam alterações
  com `IUnitOfWork.SaveChangesAsync`; a exclusão de grupo carrega os endpoints do grupo,
  desvincula-os via domínio, remove o grupo e salva tudo em uma única transação do EF Core. DTOs de
  Application são reutilizados como resposta HTTP com mapeamento manual; os contratos da API cobrem
  apenas a entrada. No frontend, TanStack Query, React Hook Form + Zod e CSS Modules, com
  componentes de UI pequenos somente quando reutilizados; sem estado global extra, biblioteca de UI
  ou camadas de serviço/repositório no browser.
- **Rationale**: atende ao pedido explícito de manter o código simples, preservando um ponto único
  e explícito de commit (`IUnitOfWork`) sem introduzir genéricos ou cerimônia de CQRS; reduz
  indireção, tempo de onboarding e superfície de manutenção sem abrir mão de isolamento
  multi-tenant, Result pattern, validações ou testabilidade. A constituição já exige justificar
  complexidade adicional, e estes guardrails tornam a regra concreta e verificável em revisão.
- **Alternatives considered**: Clean Architecture completa com MediatR, pipelines CQRS,
  AutoMapper, Specification e Unit of Work genérico (cerimônia e dependências desproporcionais para
  um recorte de cadastro/CRUD); repositório genérico (esconde consultas e dificulta filtros
  multi-tenant explícitos); remover `IUnitOfWork` e fazer repositórios chamarem `SaveChanges`
  internamente (descartado pelo pedido do usuário de manter `IUnitOfWork`; o ponto explícito de
  commit também simplifica orquestração e testes); mover `PagedResult<T>` para Domain (mistura tipo
  de paginação com o domínio) ou mover as interfaces de repositório para Application (contraria a
  constituição, que exige interfaces em Domain) — descartados em favor de `UptimeX.Shared` como
  projeto folha; abstrações preventivas para funcionalidades futuras (violam YAGNI e a governança de
  complexidade).

## Decision: Isolamento multi-tenant no servidor

- **Decision**: `ICurrentUser` expõe `TenantId` e `UserId` resolvidos das claims do principal
  autenticado (`tenant_id`/`org_id` com fallback para `sub`). Todo método de repositório exige
  `tenantId` e filtra explicitamente por ele; nenhum método sem escopo é exposto. Recursos de outro
  tenant respondem 404, indistinguível de recurso inexistente. O relacionamento endpoint-grupo usa
  chave estrangeira composta `(group_id, tenant_id)` para impedir associação entre tenants no banco.
- **Rationale**: atende ao princípio NON-NEGOTIABLE II e reduz risco de vazamento por consultas
  esquecidas ou IDs manipulados. O filtro explícito é auditável em cada repositório; o 404 evita
  enumeração de recursos.
- **Alternatives considered**: filtro global de EF Core por tenant (arriscado para futuros jobs em
  background e fácil de esquecer em consultas ignorando filtros); confiar apenas na camada
  Application (sem defesa no banco para vínculo de grupo); retornar 403 (revela que o ID existe).

## Decision: Autenticação nesta entrega

- **Decision**: Produção usa autenticação JWT Bearer validada por issuer, audience e chave de
  assinatura fornecidos por configuração/ambiente. A emissão de tokens, refresh tokens e usuários
  pertence à funcionalidade de autenticação. Para viabilizar desenvolvimento e validação manual
  antes dela, um handler de desenvolvimento aceita headers `X-Dev-Tenant-Id` e `X-Dev-User-Id`
  somente quando `ASPNETCORE_ENVIRONMENT=Development` e `DevAuth:Enabled=true`, com falha de startup
  se habilitado fora de Development. Testes de integração usam um handler de autenticação de teste.
- **Rationale**: mantém o backend protegido por padrão e testável de ponta a ponta sem implementar
  escopo de autenticação fora da especificação.
- **Alternatives considered**: desabilitar autorização em Development (risco de configuração
  insegura); implementar login/JWT completo agora (expande escopo e antecipa outra feature);
  somente testes automatizados sem validação manual (prejudica o quickstart e o desenvolvimento do
  frontend).

## Decision: Modelo de dados e estratégia de exclusão

- **Decision**: PostgreSQL com tabelas `endpoints` e `endpoint_groups`. IDs UUIDv7 gerados na
  aplicação. Endpoint possui `IsDeleted`/`DeletedAtUtc` para soft delete e todo repositório exclui
  registros removidos; grupos são removidos fisicamente e o handler limpa o vínculo dos endpoints
  na mesma transação. Códigos HTTP esperados são armazenados como `integer[]` normalizado
  (ordenado, único, não vazio) e validado na Application/Domain. Timestamps em UTC via
  `TimeProvider`.
- **Rationale**: soft delete de endpoint cumpre FR-012 e preserva históricos futuros; grupo não
  possui dependência histórica e pode ser removido, mantendo endpoints sem grupo. UUIDv7 melhora
  localidade de índices; `TimeProvider` torna testes determinísticos.
- **Alternatives considered**: exclusão física de endpoints (perderia referência histórica);
  soft delete de grupos (mais complexidade sem requisito de auditoria); tabela normalizada para
  códigos esperados (over-engineering para listas curtas); IDs sequenciais (exposição de volume e
  enumeração).

## Decision: Contrato REST e tratamento de erros

- **Decision**: rotas versionadas `/api/v1/endpoints` e `/api/v1/groups`; JSON camelCase; criação
  retorna 201 com `Location`; listagens retornam envelope paginado `{ items, page, pageSize,
  totalItems, totalPages }`; atualização de configuração usa `PUT`, alternância de estado usa
  `PATCH /endpoints/{id}/status`, exclusões retornam 204. Erros usam ProblemDetails (RFC 9457) com
  dicionário `errors` por campo e `code` para conflitos (nome de grupo duplicado retorna 409).
  Filtro de grupo aceita `groupId` ou `ungrouped=true`, mutuamente exclusivos.
- **Rationale**: contrato previsível e documentável em Swagger/OpenAPI, com validação padronizada
  para o frontend. A confirmação de exclusão é responsabilidade da interface; a API não exige corpo
  extra em DELETE.
- **Alternatives considered**: GraphQL (fora da stack e desnecessário); PATCH genérico para toda
  edição (mais complexo de validar que PUT completo); retornar listas sem paginação (não escala para
  1.000 endpoints).

## Decision: Validação em duas camadas

- **Decision**: FluentValidation nos comandos/queries da Application com mensagens em PT-BR por
  campo, convertidas em `Error.Validation` (Result pattern); invariantes das entidades Domain
  também rejeitam estados inválidos retornando `Result` de falha. URL validada como URI absoluta
  HTTP/HTTPS (máx. 2048), método em lista fechada, intervalo 30–86.400 s, timeout 1–120 s e ≤
  intervalo, códigos únicos em 100–599, nome de endpoint 1–100, grupo 1–80 com descrição até 255 e
  nome normalizado único por tenant.
- **Rationale**: atende FR-002 a FR-008, FR-017, FR-023 e FR-024; validação de entrada amigável na
  borda e proteção de invariantes no domínio mesmo se outro adaptador for adicionado. O Result
  pattern garante que falha de validação não lança exceção nem persiste alteração parcial.
- **Alternatives considered**: validação apenas em DataAnnotations (regras cruzadas e mensagens
  PT-BR limitadas); validação apenas no domínio (erros menos amigáveis e sem mapa de campos).

## Decision: Frontend SaaS e estado do servidor

- **Decision**: Vite + React + TypeScript, React Router para rotas `/endpoints`, `/endpoints/new`,
  `/endpoints/:id`, `/endpoints/:id/edit` e `/groups`; TanStack Query para cache/invalidação após
  mutações; React Hook Form + Zod para formulários com mensagens PT-BR espelhando o contrato; CSS
  Modules com design tokens próprios para cards, tabela, badges de status, modais de confirmação e
  toasts. Cliente HTTP tipado trata ProblemDetails e anexa Bearer token (ou headers de dev apenas em
  Development).
- **Rationale**: entrega visual SaaS consistente sem acoplar a um kit de UI pesado; invalidação de
  cache garante SC-004 (alterações visíveis na próxima consulta sem recarregar a página).
- **Alternatives considered**: Redux Toolkit (estado de servidor é melhor servido por TanStack
  Query); biblioteca de componentes pronta (maior bundle e menos controle visual); Tailwind
  (válido, porém CSS Modules evita dependência adicional de build).

## Decision: Testes e CI

- **Decision**: testes unitários de Domain e Application (xUnit) para invariantes, validadores e
  contratos do Result pattern (sucesso com valor, falha com `ErrorType` esperado e ausência de
  exceções em fluxos esperados); testes de integração da API com `WebApplicationFactory` e
  `Testcontainers.PostgreSql`, cobrindo fluxos P1–P3, paginação/filtros, validações, mapeamento
  Result → 400/404/409, erro inesperado → 500 genérico e isolamento entre tenants; testes de
  frontend com Vitest + React Testing Library + MSW; workflow GitHub Actions com jobs de backend
  (`dotnet test`) e frontend (`npm ci`, testes e build). Docker Compose sobe PostgreSQL para
  desenvolvimento local.
- **Rationale**: cumpre o princípio V e verifica os critérios SC-001 a SC-007 com banco real e
  sem mocks de persistência nos testes de integração; testes do Result pattern garantem que erros
  esperados permaneçam explícitos e não dependam de middleware de exceções.
- **Alternatives considered**: banco em memória (não valida constraints/array do PostgreSQL);
  Cypress/Playwright (E2E adicionaria tempo e infraestrutura não exigidos pelo MVP; testes de
  componente + integração de API cobrem os fluxos).

## Decision: Cache e desempenho

- **Decision**: não usar Redis nesta entrega. Consultas de lista usam índices `(tenant_id,
  is_deleted, name)`, `(tenant_id, group_id, is_deleted)` e `(tenant_id, is_active, is_deleted)`;
  busca por nome/URL usa correspondência parcial case-insensitive com escape de curingas.
- **Rationale**: 1.000 endpoints por tenant não exigem cache e cachear listas introduziria
  invalidação complexa sem ganho mensurável. Índices cobrem ordenação e filtros principais.
- **Alternatives considered**: cache Redis das listagens (risco de dados desatualizados após
  mutações); busca full-text (over-engineering para 1.000 registros).

## Resolved unknowns

- Versões do runtime e do frontend: .NET 10 / C# 14 / EF Core 10 / Node 22 / React + Vite.
- Mecanismo de autenticação durante o desenvolvimento: handler restrito a Development; JWT Bearer
  em produção.
- Semântica de exclusão: soft delete de endpoint; exclusão física de grupo com desvinculação de
  endpoints.
- Filtro "sem grupo": parâmetro booleano `ungrouped` mutuamente exclusivo com `groupId`.
- Result pattern: tipos próprios em `UptimeX.Domain/Common`; Domain e Application retornam
  `Result`/`Result<T>`; exceções apenas para falhas inesperadas; mapeamento HTTP via
  `ResultHttpExtensions` preserva o contrato ProblemDetails existente.
- Simplicidade: guardrails registrados em `plan.md` e nesta pesquisa; seis projetos no backend
  (Domain, Shared, Application, Infrastructure, API e Tests), com `UptimeX.Shared` folha para
  primitivos transversais como `PagedResult<T>`; sem MediatR, AutoMapper, repositório genérico,
  Specification, eventos de domínio, pipelines ou biblioteca de UI; `IUnitOfWork` simples é mantido
  por decisão explícita do usuário; abstrações novas exigem justificativa no PR.
- Nenhum `NEEDS CLARIFICATION` permanece no Technical Context.
