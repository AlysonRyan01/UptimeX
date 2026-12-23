# UptimeX

**Monitoramento de disponibilidade de APIs, com incidentes automáticos, alertas por WhatsApp e painel em tempo real.**

[![CI](https://github.com/AlysonRyan01/UptimeX/actions/workflows/ci.yml/badge.svg)](https://github.com/AlysonRyan01/UptimeX/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![React 18](https://img.shields.io/badge/React-18-61DAFB)
![PostgreSQL 16](https://img.shields.io/badge/PostgreSQL-16-4169E1)
![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-green)

![Painel do UptimeX com um incidente em andamento](docs/images/dashboard.png)

<sub>Tela real da aplicação, com dados de demonstração.</sub>

O usuário cadastra suas APIs, o UptimeX as verifica periodicamente e, quando uma cai, abre um
incidente, avisa a equipe e atualiza o painel sozinho. É um SaaS multi-organização, feito de ponta a
ponta: API, processamento em segundo plano, interface web, testes e infraestrutura local.

## O que ele faz

- **Cadastro de endpoints** com método, intervalo, timeout, códigos esperados e grupos.
- **Verificação automática**, com histórico, e verificação manual sob demanda.
- **Incidentes** abertos após falhas consecutivas e encerrados na recuperação, com disponibilidade
  calculada por período.
- **Alertas por WhatsApp** de queda e recuperação, com preferências por usuário.
- **Painel em tempo real** com status, disponibilidade, tempo de resposta e últimas verificações.
- **Contas e sessões** com login, renovação, logout e recuperação de senha.

## Problemas de engenharia resolvidos

| Problema | Solução | Onde ver |
|---|---|---|
| Várias instâncias não podem verificar o mesmo endpoint ao mesmo tempo | Reserva atômica no PostgreSQL com `FOR UPDATE SKIP LOCKED` e trava com expiração | [`EndpointHealthRepository`](src/UptimeX.Infrastructure/Persistence/Repositories/EndpointHealthRepository.cs) |
| A URL é escolhida pelo usuário, o que abre espaço para SSRF | O IP é validado no momento da conexão; redes internas e metadados de nuvem são bloqueados e redirecionamentos não são seguidos | [`DestinationGuard`](src/UptimeX.Infrastructure/Monitoring/DestinationGuard.cs), [`HttpEndpointProbe`](src/UptimeX.Infrastructure/Monitoring/HttpEndpointProbe.cs) |
| Falha no WhatsApp não pode perder aviso nem atrasar o monitoramento | O aviso é gravado na mesma transação do incidente e entregue depois via RabbitMQ, com novas tentativas | [`Notifications`](src/UptimeX.Infrastructure/Notifications) |
| Resolução manual e automática do mesmo incidente ao mesmo tempo | Concorrência otimista e índice único parcial: só um incidente aberto por endpoint | [`IncidentConfiguration`](src/UptimeX.Infrastructure/Persistence/Configurations/IncidentConfiguration.cs) |
| Roubo de refresh token | Rotação a cada uso, apenas o hash no banco e revogação da sessão quando há reuso | [`RefreshHandler`](src/UptimeX.Application/Auth/Commands/Refresh/RefreshHandler.cs) |
| Uma organização nunca pode ver dados de outra | Filtro por tenant no servidor, também no tempo real, coberto por testes de isolamento | [`Isolation`](tests/UptimeX.Api.IntegrationTests/Isolation) |
| Tempo real com mais de uma instância | SignalR com backplane Redis; o servidor envia só um aviso, agrupado, e o navegador consulta a API | [`Realtime`](src/UptimeX.Infrastructure/Realtime) |
| Painel rápido com muito histórico | Índice dedicado; teste automatizado com 1 milhão de verificações exige resposta abaixo de 2 s | [`DashboardPerformanceTests`](tests/UptimeX.Api.IntegrationTests/Dashboard/DashboardPerformanceTests.cs) |

## Tecnologias

| Camada | Ferramentas |
|---|---|
| Backend | C#, ASP.NET Core (.NET 10), Entity Framework Core, FluentValidation, Serilog, Swagger |
| Dados e mensageria | PostgreSQL, RabbitMQ, Redis |
| Segundo plano e tempo real | Quartz.NET, SignalR |
| Frontend | React, TypeScript, Vite, TanStack Query, React Hook Form, Zod, CSS Modules |
| Testes | xUnit, Testcontainers, Vitest, Testing Library, MSW |
| Entrega | Docker Compose, GitHub Actions |

## Arquitetura

```mermaid
flowchart LR
    U[Navegador<br/>React] -->|REST / WebSocket| API[API ASP.NET Core]
    API --> DB[(PostgreSQL)]
    API <-->|backplane| R[(Redis)]
    API -->|verificações HTTP| T[APIs monitoradas]
    API -->|avisos| MQ[[RabbitMQ]]
    MQ --> API
    API --> E[Evolution API<br/>WhatsApp]
```

O backend é dividido em camadas, com as dependências apontando para o domínio:

```text
src/
  UptimeX.Domain          entidades, regras de negócio e Result pattern
  UptimeX.Application     casos de uso (um handler por caso de uso)
  UptimeX.Infrastructure  banco, monitoramento, mensageria e tempo real
  UptimeX.Api             controllers, autenticação e erros (ProblemDetails)
  UptimeX.Shared          tipos transversais
frontend/                 SPA organizada por funcionalidade
tests/                    domínio, aplicação e integração
specs/                    especificação, plano e tarefas de cada funcionalidade
```

Decisões deliberadas: erros esperados são valores de retorno, não exceções; e não há MediatR,
AutoMapper nem repositório genérico. As regras estão na
[constituição do projeto](.specify/memory/constitution.md).

## Qualidade

- Mais de **700 testes** automatizados no backend e no frontend.
- Testes de integração contra **PostgreSQL, RabbitMQ e Redis reais**, em containers.
- Testes de contrato da API, de isolamento entre organizações e de vazamento de segredos em logs.
- Build e testes executados no GitHub Actions a cada pull request.

## Como foi construído

Cada funcionalidade passou por especificação, plano, tarefas e implementação, usando o
[GitHub Spec Kit](https://github.com/github/spec-kit) com assistência de IA. Os documentos, com as
alternativas descartadas em cada decisão, estão em [`specs/`](specs).

## Rodando localmente

Só é preciso ter o Docker:

```bash
git clone https://github.com/AlysonRyan01/UptimeX.git
cd UptimeX
docker compose --profile full up -d --build
```

| Serviço | Endereço |
|---|---|
| Aplicação | http://localhost:5173 |
| Swagger | http://localhost:5080/swagger |

Crie uma conta e cadastre `https://jsonplaceholder.typicode.com/posts/1`. Para ver um incidente,
cadastre `https://postman-echo.com/status/500`.

Os testes precisam do Docker, do SDK do .NET 10 e do Node 22:

```bash
dotnet test UptimeX.sln
cd frontend && npm ci && npm test -- --run
```

Variáveis, limites e regras de cada funcionalidade: [docs/configuracao.md](docs/configuracao.md).

## Estado atual

As funcionalidades acima estão implementadas e rodam localmente. O que ainda falta:

- validar a entrega de mensagens com um número real de WhatsApp;
- preparar a configuração de produção (o `docker-compose.yml` é de desenvolvimento).

## Autor e licença

[Alyson Ryan Ullirsch](https://github.com/AlysonRyan01). Distribuído sob a [licença MIT](LICENSE).

O visual é adaptado do [Horizon UI](https://github.com/horizon-ui) (MIT); a fonte DM Sans usa a
licença OFL. Os avisos completos estão em [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
