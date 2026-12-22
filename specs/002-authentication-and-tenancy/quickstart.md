# Quickstart: Autenticação e Gestão de Usuários/Organizações

**Feature**: `002-authentication-and-tenancy` | Contrato: [contracts/openapi.yaml](./contracts/openapi.yaml) |
Modelo: [data-model.md](./data-model.md)

Guia de validação ponta a ponta. Não contém código de implementação.

## Pré-requisitos

- .NET 10 SDK, Node.js 22, Docker (PostgreSQL via `docker compose up -d postgres`).
- Backend: `ConnectionStrings__Default`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__Key` (≥ 32 caracteres,
  por variável de ambiente), `DevAuth__Enabled=false`, `Evolution__Enabled=false` (Development) e
  `Frontend__BaseUrl=http://localhost:5173`.
- Para envio real: container da Evolution API (perfil `whatsapp` do `docker-compose.yml`) com
  instância conectada e `Evolution__BaseUrl`, `Evolution__ApiKey`, `Evolution__Instance`.
- Frontend: `npm ci`; proxy `/api` do Vite para `http://localhost:5080` (mesma origem).

## Comandos

```bash
dotnet run --project src/UptimeX.Api            # API em http://localhost:5080
(cd frontend && npm run dev)                    # SPA em http://localhost:5173
dotnet test UptimeX.sln                         # inclui Testcontainers
(cd frontend && npm test -- --run && npm run build)
```

## Cenários de validação (API)

| # | Cenário | Resultado esperado |
| --- | --- | --- |
| A1 | Cadastro válido (nome, e-mail, WhatsApp, senha ≥ 10) | 201, cookie `uptimex_rt` HttpOnly, `accessToken`, `organization` criada |
| A2 | Cadastro com e-mail repetido (qualquer caixa) | 409 `email_already_registered`, nada criado |
| A3 | Cadastro com WhatsApp inválido, senha curta, e-mail inválido | 400 com `errors` por campo em PT-BR |
| A4 | Login correto / senha errada / e-mail inexistente / conta bloqueada | 200 / 401 `invalid_credentials` idêntico nos três últimos |
| A5 | 5 senhas erradas seguidas e depois a senha correta | 401 até o fim dos 15 min; depois 200 e contador zerado |
| A6 | `GET /endpoints` sem token, com token adulterado, expirado ou de sessão revogada | 401 |
| A7 | Refresh com cookie válido | 200, novo cookie; o cookie anterior não funciona mais |
| A8 | Reusar o cookie anterior > 10 s depois | 401 e a sessão inteira é revogada (access token atual também falha) |
| A9 | Reusar o cookie anterior em ≤ 10 s | 401 sem revogar a sessão do usuário legítimo |
| A10 | Logout | 204; refresh e access token da sessão falham; outra sessão do mesmo usuário segue válida |
| A11 | `forgot` com e-mail existente e inexistente | 202 idêntico (corpo e tempo similares); só a conta existente gera mensagem de WhatsApp |
| A12 | `reset` com o token recebido | 204; login com a senha nova funciona; todas as sessões antigas revogadas |
| A13 | Reusar, expirar (> 1 h) ou usar token substituído por nova solicitação | 400 com erro em `token`; senha inalterada |
| A14 | Excesso de login/cadastro/recuperação pelo mesmo IP | 429 `rate_limited` com `Retry-After` |

Em desenvolvimento e testes a mensagem de recuperação aparece no console da API (modo
`Evolution__Enabled=false`) ou no coletor em memória dos testes; nunca em log estruturado.

## Isolamento entre organizações (com JWT reais)

1. Cadastrar as contas A e B; cada uma cria endpoints e grupos.
2. Com o token de A: listar mostra só os de A; `GET/PUT/PATCH/DELETE` em endpoint e grupo de B → 404
   idêntico a id inexistente; atribuir grupo de B a endpoint de A → 400 genérico de validação.
3. Enviar `tenantId` no corpo/query e `X-Dev-Tenant-Id` nos cabeçalhos com `DevAuth` desligado → sem efeito.
4. Subir a API com `DevAuth__Enabled=true` e `ASPNETCORE_ENVIRONMENT=Production` → falha ao iniciar.
5. Desativar o usuário A no banco → o access token ainda não expirado passa a retornar 401.

## Cenários de validação (UI)

1. Acessar `/endpoints` sem sessão → redireciona para `/entrar`; após login retorna a `/endpoints`.
2. Cadastro em `/cadastro` com erros por campo; sucesso leva à lista vazia com nome e botão "Sair" no cabeçalho.
3. Recarregar a página mantém a sessão (refresh silencioso); expirar o access token no meio de uma
   ação repete a ação sem pedir senha; refresh inválido leva ao login.
4. `/recuperar-senha` mostra sempre a mesma confirmação; `/redefinir-senha#token=...` valida a senha
   nova, remove o token da barra de endereço e leva ao login.
5. Logado, `/entrar` e `/cadastro` redirecionam para `/endpoints`. "Sair" volta ao login e o botão
   Voltar do navegador não expõe telas protegidas.

## Checklist de simplicidade e segurança

- Seis projetos, sem MediatR/AutoMapper/repositório genérico/Specification/eventos/pipelines/cache;
  novas interfaces limitadas às seis do plano; handlers `sealed` concretos.
- Nenhum log (Serilog) contém senhas, tokens, links, `apikey` da Evolution ou corpo das mensagens.
- Banco guarda apenas hash de senha, de refresh token e de token de redefinição.

## Critérios de sucesso

SC-001/SC-002 (tempos de cadastro e login) validados pelo fluxo de UI acima; SC-003/SC-004 pelos
testes de isolamento e de 401; SC-005/SC-006 por A7–A13; SC-007 por revisão de logs e esquema;
SC-008 pelo cenário UI 3; SC-009 por A4 e A11.

## Resultados da validação (2026-12-22)

- **Automatizados**: `dotnet test UptimeX.sln` (Domain 96, Application 93, API 83) e frontend
  (`npm test -- --run` 62 testes, `npm run build`) passando. A1–A14, o isolamento e os cenários de UI
  1–5 têm cobertura automatizada; SC-007 é verificado por `LogHygieneTests`.
- **Stack real** (`docker compose --profile full up -d --build`, via nginx em `:5173`): cadastro 201
  com cookie `uptimex_rt`; e-mail repetido 409; `me` 200; criação de endpoint 201; refresh 200;
  `forgot` 202 idêntico para conta existente e inexistente; link impresso apenas no console
  (`Evolution__Enabled=false`); `reset` 204 e reuso 400; access token anterior 401; login com a senha
  nova 200 e com a antiga 401; nenhum segredo nos logs estruturados.
- **Não executado**: entrega real por WhatsApp pela Evolution API (exige instância conectada a um
  número). Rota, cabeçalho e corpo do cliente seguem a série v2 e continuam a confirmar contra a
  versão fixada no `docker-compose.yml`.
- Ajuste encontrado na validação: nada aplicava as migrations no Docker; foi adicionada a opção
  `Database__MigrateOnStartup` (desligada por padrão, ligada no `docker-compose.yml`).
