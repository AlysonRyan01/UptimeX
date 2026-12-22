<!--
Sync Impact Report
==================
Version change: 1.2.0 → 1.2.1
Bump rationale: PATCH — documents the `Unauthorized` error type (401) already used by feature
002-authentication-and-tenancy among the expected Result errors; no principle added or redefined.
Modified principles:
  - VI. Result Pattern no Backend (lists `Unauthorized` and its 401 ProblemDetails mapping)
Added principles:
  - None
Added sections:
  - None
Removed sections:
  - None
Follow-up TODOs:
  - None
-->

# UptimeX Constitution

## Core Principles

### I. Arquitetura em Camadas e Isolamento de Domínio (NON-NEGOTIABLE)

O backend UptimeX MUST ser uma Web API em C#/.NET (ASP.NET Core) organizada nas camadas
Domain, Application, Infrastructure, API e Tests, com o projeto folha UptimeX.Shared para tipos
transversais sem regras de negócio. As dependências MUST apontar para dentro: Shared MUST NOT
referenciar nenhum outro projeto; Domain MUST NOT referenciar Infrastructure, API, EF Core ou
frameworks de entrega (podendo referenciar apenas Shared). Regras de
negócio — incluindo configuração de monitoramento, avaliação de falhas consecutivas, ciclo de
vida de incidentes e autorização por tenant — MUST residir em Domain/Application, enquanto
controllers MUST apenas traduzir transporte HTTP. Adaptadores de EF Core/PostgreSQL, Redis,
RabbitMQ, SignalR e provedores externos MUST ficar em Infrastructure atrás de interfaces de
Application/Domain. Qualquer violação de direção de dependência MUST bloquear o merge.

Rationale: separar domínio e infraestrutura mantém o comportamento crítico de monitoramento
testável e permite trocar mecanismos de persistência ou mensageria sem reescrever regras.

### II. Isolamento Multi-Tenant (NON-NEGOTIABLE)

Toda consulta ou mutação sobre endpoints, verificações, incidentes, notificações, preferências
e configurações MUST ser filtrada no servidor pelo usuário ou organização autenticada. Um usuário
MUST NOT conseguir visualizar, editar ou excluir dados de outro usuário, mesmo informando
identificadores de recursos alheios. Testes automatizados MUST provar a negação de acesso
cruzado para cada recurso exposto. A autenticação MUST usar JWT com refresh tokens; logout MUST
invalidar o refresh token; recuperação de senha MUST usar tokens de uso único com expiração; e
senhas MUST ser armazenadas apenas com hash forte e salt. Controles de acesso MUST ser aplicados
no backend e MUST NOT depender do frontend.

Rationale: o isolamento entre usuários é a regra crítica de segurança do produto; uma falha
expõe disponibilidade, latência e histórico operacional de terceiros.

### III. Monitoramento Confiável e Preciso

O sistema MUST executar verificações HTTP periódicas automaticamente, sem depender de
requisições do usuário, por meio de background jobs com Quartz.NET. Cada execução MUST ser
persistida exatamente uma vez com data/hora, código HTTP, tempo de resposta, status, mensagem
de erro e duração da falha quando aplicável. O cadastro de endpoint MUST suportar nome, URL,
método HTTP, intervalo, timeout máximo, códigos HTTP esperados, estado ativo/inativo e
organização por projeto ou grupo. A API MUST ser declarada offline somente após atingir o limite
configurável de falhas consecutivas, reduzindo falsos positivos. Incidentes MUST ser abertos
automaticamente na indisponibilidade, registrar início e recuperação, calcular duração e permitir
resolução manual com descrição. Falhas individuais de uma verificação MUST NOT interromper o
agendamento das demais, e o agendamento MUST ser reconciliado após reinício do processo.

Rationale: métricas e incidentes só são úteis se cada verificação for registrada de forma
confiável, previsível e resistente a falhas transitórias.

### IV. Notificações Assíncronas e Observabilidade em Tempo Real

Notificações de indisponibilidade e recuperação MUST ser enfileiradas em RabbitMQ e processadas
por background workers, integrando-se à Evolution API em container para envio via WhatsApp.
Preferências de notificação e histórico de envios MUST ser persistidos por usuário/organização.
Falhas no envio MUST NOT bloquear a execução das verificações nem o registro de incidentes, e
MUST ser retentadas com tratamento de idempotência para evitar mensagens duplicadas. O dashboard
MUST expor em tempo real, via SignalR, total de endpoints monitorados, APIs online/offline,
disponibilidade geral, tempo médio de resposta, incidentes ativos e últimas verificações, todos
derivados de dados persistidos. O backend MUST usar Serilog para logs estruturados com
identificadores de correlação e MUST NOT registrar tokens, senhas ou segredos.

Rationale: notificações e atualizações em tempo real são caminhos críticos de experiência, mas
não podem comprometer a coleta de disponibilidade nem vazar dados sensíveis.

### V. Qualidade, Testes e Entrega Contínua

Testes MUST usar xUnit e Testcontainers para integração com PostgreSQL, Redis e RabbitMQ reais
em container, além de testes unitários para regras de domínio. Devem existir testes cobrindo
monitoramento periódico, limite de falhas consecutivas, ciclo de vida de incidentes, isolamento
multi-tenant, autenticação/refresh tokens e despacho de notificações. Validações de entrada MUST
usar FluentValidation nas fronteiras da aplicação. A documentação da API MUST ser mantida em
Swagger/OpenAPI. A aplicação MUST ser containerizável com Docker e o pipeline de GitHub Actions
MUST executar build e testes do backend e do frontend, bloqueando o merge em caso de falha.
Segredos MUST ser fornecidos por variáveis de ambiente ou gerenciador de segredos e MUST NOT ser
versionados.

Rationale: a natureza contínua do monitoramento exige regressões detectadas cedo e ambientes
reproduzíveis para validar integrações reais.

### VI. Result Pattern no Backend (NON-NEGOTIABLE)

O backend MUST usar um Result pattern próprio, sem biblioteca externa, com `Result`, `Result<T>`,
`Error` e `ErrorType` em `UptimeX.Domain/Common`. Entidades de Domain e handlers de Application
MUST retornar `Result`/`Result<T>` para erros esperados (validação, não encontrado, conflito e não
autenticado — `ErrorType.Unauthorized` criado por `Error.Unauthorized(code, message)`), sem
lançar exceções como controle de fluxo e sem alterar estado quando a operação falhar. Validações
com FluentValidation MUST ser convertidas em erro de validação com mensagens por campo em PT-BR.
Controllers MUST traduzir o resultado para ProblemDetails (RFC 9457): validação → 400 com `errors`
por campo, não encontrado ou recurso de outro tenant → 404 genérico sem revelar existência e
conflito → 409 com código estável e não autenticado (credenciais, refresh token ou sessão
inválidos) → 401 com `code` estável e mensagem uniforme que não revela a causa. Exceções MUST
ser reservadas a falhas inesperadas e capturadas
por middleware, que registra com Serilog e responde 500 genérico com identificador de correlação,
sem detalhes internos ou segredos. Testes MUST cobrir caminhos de sucesso e falha sem esperar
exceções para fluxos esperados.

Rationale: erros esperados explícitos no tipo de retorno tornam o fluxo previsível, garantem o
mesmo contrato ProblemDetails para o frontend e evitam exceções como controle de fluxo.

### VII. Simplicidade e Mínimo de Abstrações (NON-NEGOTIABLE)

O código MUST ser o mais simples possível e atender aos requisitos com o mínimo de abstrações. O
backend MUST manter exatamente os seis projetos obrigatórios (Domain, Shared, Application,
Infrastructure, API e Tests), sem projetos extras. O projeto `UptimeX.Shared` MUST ser folha, sem
referências a outros projetos, contendo apenas primitivos transversais usados por mais de uma
camada (como `PagedResult<T>`), sem regras de negócio, acesso a dados ou dependências de framework
de entrega. Interfaces são restritas aos repositórios
específicos, a `IUnitOfWork` simples (apenas `SaveChangesAsync`, para confirmar a unidade de
trabalho) e a `ICurrentUser`, além de fronteiras reais de infraestrutura. Handlers, validadores,
serviços e entidades MUST ser classes concretas `sealed`, sem interface própria; cada caso de uso
tem um handler concreto injetado diretamente no controller. São proibidos, sem emenda a esta
constituição, MediatR, AutoMapper, repositório genérico, `IUnitOfWork` genérico, Specification
pattern, eventos de domínio, pipeline behaviors, decorators ou cache. Repositórios específicos
consultam, adicionam e removem agregados rastreados; cada handler confirma a unidade de trabalho
uma vez com `IUnitOfWork.SaveChangesAsync`, e operações que alteram múltiplas entidades MUST
ocorrer na mesma transação do EF Core. DTOs de Application MUST ser reutilizados como resposta HTTP
com mapeamento manual; contratos da API cobrem apenas a entrada. No frontend, o estado do servidor
MUST usar TanStack Query, formulários MUST usar React Hook Form + Zod e estilos MUST usar CSS
Modules, com componentes de UI pequenos somente quando reutilizados; são proibidos Redux, Zustand,
biblioteca de UI, design system ou camada extra de serviços/repositórios no browser. Toda nova
abstração, dependência ou camada MUST resolver um problema concreto, ter justificativa registrada
no PR e substituir a alternativa mais simples descartada; abstrações especulativas MUST ser
removidas.

Rationale: menos indireção e cerimônia reduzem custo de manutenção e onboarding sem sacrificar
isolamento multi-tenant, Result pattern, validações ou testabilidade; a constituição já exige
justificar complexidade adicional, e estas regras tornam o critério concreto e verificável.

## Restrições Tecnológicas e de Arquitetura

A stack definida é vinculante; substituições MUST ocorrer por emenda a esta constituição.

| Camada | Tecnologia obrigatória |
| --- | --- |
| Backend | ASP.NET Core Web API, C# |
| ORM | Entity Framework Core |
| Banco de dados | PostgreSQL |
| Cache | Redis |
| Mensageria | RabbitMQ |
| Tempo real | SignalR |
| Background jobs | Quartz.NET |
| Notificações | Evolution API (WhatsApp) em container |
| Validação | FluentValidation |
| Logs | Serilog |
| Testes | xUnit + Testcontainers |
| Documentação | Swagger / OpenAPI |
| Containerização | Docker |
| CI/CD | GitHub Actions |
| Frontend | React + TypeScript com visual de SaaS |

O backend MUST manter as camadas Domain, Shared, Application, Infrastructure, API e Tests como
projetos ou módulos separados, com `UptimeX.Shared` como projeto folha sem dependências. O
frontend MUST ser uma SPA em React + TypeScript que consuma a API sem
duplicar regras de negócio ou decisões de autorização. PostgreSQL MUST ser a fonte de verdade
para endpoints, verificações, incidentes, usuários e notificações; Redis MUST ser usado apenas
como cache ou estado efêmero. RabbitMQ MUST intermediar notificações assíncronas e a Evolution
API MUST ser executada em container próprio.

## Segurança, Operação e Fluxo de Desenvolvimento

O sistema MUST oferecer cadastro de usuários, login, logout, JWT, refresh tokens, recuperação
de senha e controle de acesso com isolamento dos dados por usuário ou organização. Todo recurso
deve ser protegido por autenticação, exceto endpoints públicos explicitamente documentados.
A autorização MUST ser verificada no backend em cada consulta e comando, incluindo filtros por
tenant no repositório ou specification de domínio.

O monitoramento MUST registrar execuções, métricas de disponibilidade e latência, histórico
filtrável por endpoint, período, status e código HTTP, além de incidentes com histórico e
duração. O fluxo de entrega MUST seguir o Spec Kit: cada funcionalidade MUST passar por
especificação (`/speckit.specify`), planejamento (`/speckit.plan`), tarefas (`/speckit.tasks`) e
implementação (`/speckit.implement`), com verificação de conformidade constitucional no plano e
no merge. Migrações de banco MUST ser revisadas e compatíveis com a estratégia de implantação.
Mudanças que introduzam complexidade adicional MUST justificar o benefício e registrar a
alternativa mais simples descartada.

## Governance

Esta constituição substitui práticas anteriores e é a fonte de verdade para decisões de
arquitetura, segurança, qualidade e entrega do UptimeX.

Emendas MUST ser propostas por escrito com motivação, impacto e plano de migração quando houver
quebra de compatibilidade, aprovadas pelos mantenedores do projeto e registradas via fluxo
`/speckit.constitution`. A versão MUST seguir SemVer: MAJOR para remoção ou redefinição
incompatível de princípios/governança; MINOR para novo princípio, seção ou expansão material;
PATCH para esclarecimentos e correções não semânticas.

Todo pull request e revisão MUST verificar conformidade com esta constituição. Violações MUST
ser justificadas explicitamente e aprovadas antes do merge; complexidade desnecessária MUST ser
rejeitada. A conformidade MUST ser reavaliada em cada plano e antes de cada entrega.

**Version**: 1.2.1 | **Ratified**: 2026-12-22 | **Last Amended**: 2026-12-22
