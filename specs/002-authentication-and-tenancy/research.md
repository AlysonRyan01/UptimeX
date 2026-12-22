# Research: Autenticação e Gestão de Usuários/Organizações

**Feature**: `002-authentication-and-tenancy` | **Date**: 2026-12-22

Decisões herdadas da feature 001 (runtime .NET 10, camadas, Result pattern, simplicidade, Testcontainers,
React/Vite) permanecem válidas e não são repetidas.

## Decision: Hash de senha com PBKDF2 via `PasswordHasher` do framework

- **Decision**: usar `Microsoft.AspNetCore.Identity.PasswordHasher` (pacote
  `Microsoft.Extensions.Identity.Core`), que aplica PBKDF2 (HMAC-SHA512, centenas de milhares de
  iterações conforme a versão do framework) com salt aleatório por hash e formato versionado que
  permite rehash quando os parâmetros mudam. Exposto à Application por `IPasswordHasher`
  (`Hash`, `Verify`, `NeedsRehash`) com adaptador em Infrastructure. Política: 10–128 caracteres.
- **Rationale**: atende "hash forte + salt" da constituição sem dependência de terceiros além do
  pacote oficial; sem tabelas nem `UserManager` do Identity.
- **Alternatives considered**: Argon2id (pacote de terceiros, mais memória-difícil, porém nova
  dependência para o mesmo requisito); BCrypt.Net (limite de 72 bytes na senha); ASP.NET Identity
  completo (esquema e abstrações desproporcionais para um usuário por organização).

## Decision: Access token JWT curto + refresh token opaco rotativo com sessão

- **Decision**: access token JWT HS256 de 15 min (claims `sub`=UserId, `tenant_id`=OrganizationId,
  `sid`=SessionId, `jti`), usando o `Jwt:*` já configurado na 001. Refresh token é uma string
  aleatória de 256 bits (base64url), armazenada apenas como SHA-256; vive 7 dias. Cada login cria
  uma `Session`; cada refresh marca o token como usado e cria o próximo na mesma sessão. Reuso de
  token já usado **após 10 s** revoga a sessão inteira; reuso **dentro de 10 s** é negado (401) sem
  revogar, cobrindo a corrida entre abas/requisições simultâneas (edge case da spec). Logout revoga
  a sessão atual; redefinição de senha revoga todas as sessões do usuário.
- **Rationale**: cumpre FR-008 a FR-012; `Session` separada de `RefreshToken` dá um alvo único para
  revogação e para validação do access token.
- **Alternatives considered**: refresh JWT stateless (impossível revogar/detectar reuso);
  refresh sem janela de tolerância (derruba o usuário legítimo em condição de corrida);
  tolerância maior (amplia a janela de abuso).

## Decision: Validar a sessão a cada requisição

- **Decision**: em `JwtBearerEvents.OnTokenValidated`, consultar
  `ISessionRepository.IsActiveAsync(sessionId, userId)` (join Sessão × Usuário: não revogada,
  não expirada, usuário ativo). Falha → 401.
- **Rationale**: SC-005, FR-011 e FR-015 exigem efeito imediato de logout/redefinição, e o cenário 5
  da US4 exige negar acesso após desativação de conta; só o `exp` curto deixaria até 15 min de janela.
- **Alternatives considered**: apenas expiração curta (janela residual); lista de denegação em
  cache/Redis (cache é proibido pela constituição e Redis não é necessário); claim de versão de
  segurança (ainda exige consulta ao usuário por requisição, sem ganho).

## Decision: Refresh token em cookie `HttpOnly`; access token em memória

- **Decision**: cookie `uptimex_rt` com `HttpOnly`, `Secure` (quando a requisição é HTTPS),
  `SameSite=Strict`, `Path=/api/v1/auth`. O corpo das respostas devolve somente o access token e o
  usuário. O frontend guarda o access token em memória e, ao carregar a página, chama `refresh` para
  restaurar a sessão. `refresh` e `logout` só aceitam o cookie (a origem é protegida por
  `SameSite=Strict`, que cobre o CSRF dessas duas rotas).
- **Rationale**: a sessão de longa duração fica inacessível a scripts (XSS). Em dev, o proxy do Vite
  mantém a mesma origem; em produção o nginx do frontend deve fazer proxy de `/api`.
- **Alternatives considered**: `localStorage` (mais simples, vulnerável a XSS); cookie para o access
  token também (obrigaria proteção CSRF em todas as rotas).

## Decision: Recuperação de senha por WhatsApp via Evolution API

- **Decision**: o `ForgotPasswordHandler` gera token opaco (256 bits, SHA-256 no banco, 1 h),
  invalida tokens pendentes anteriores do usuário e entrega a mensagem a `IPasswordResetNotifier`,
  que apenas enfileira em `Channel<T>` e retorna. Um `BackgroundService` consome a fila e chama a
  Evolution API (`POST {BaseUrl}/message/sendText/{Instance}` com cabeçalho `apikey` e corpo
  `{ "number": "<dígitos>", "text": "<mensagem>" }`), com até 3 tentativas e espera exponencial; falhas
  são logadas sem o texto da mensagem. A resposta HTTP é a mesma exista ou não a conta, e o tempo de
  resposta não depende do envio. O link é `{Frontend:BaseUrl}/redefinir-senha#token=<token>`; o
  fragmento não é enviado a servidores, proxies ou logs de acesso, e a página de redefinição usa
  `Referrer-Policy: no-referrer` e remove o fragmento da URL após lido.
- **Rationale**: atende FR-013/FR-014 sem criar canal lateral de existência de conta (timing) e sem
  bloquear a API quando a Evolution API estiver lenta. RabbitMQ (Princípio IV) trata de notificações
  de monitoramento, que não existem nesta entrega.
- **Alternatives considered**: chamada HTTP inline (timing revela existência da conta e falha da
  Evolution vira falha da API); RabbitMQ + worker (broker novo para uma mensagem transacional; fica
  para a feature de notificações); outbox em PostgreSQL (durabilidade que o MVP não exige).
- **A confirmar na implementação**: rota, cabeçalho e formato do corpo exatos da versão da
  Evolution API usada no `docker-compose` (consultar a documentação oficial da versão fixada) e
  variáveis de ambiente do container (`SERVER_URL`, `AUTHENTICATION_API_KEY`, banco).

## Decision: Modo de desenvolvimento/testes da mensagem de recuperação

- **Decision**: `Evolution:Enabled=false` (padrão em Development) registra
  `DevelopmentPasswordResetNotifier`, que escreve a mensagem em `Console.Out` (não em Serilog),
  marcado como exclusivo de Development: a aplicação falha ao iniciar se ele estiver ativo fora de
  Development, mesmo padrão do `DevAuth`. Testes substituem `IPasswordResetNotifier` por um coletor
  em memória.
- **Rationale**: spec determina disponibilidade do link sem envio externo em dev/testes e a
  constituição proíbe registrar tokens em logs estruturados.
- **Alternatives considered**: logar o link com Serilog (viola a constituição); exigir a Evolution API
  para qualquer teste manual (atrito alto).

## Decision: Anti-enumeração e limites de tentativas

- **Decision**: (a) falha de login por e-mail inexistente, senha errada ou conta bloqueada retorna a
  mesma resposta 401 `invalid_credentials`; para e-mail inexistente executa-se um `Verify` contra um
  hash fictício para equalizar o tempo. (b) Bloqueio por conta: 5 falhas consecutivas →
  `LockoutEndUtc = agora + 15 min`; login bem-sucedido zera o contador. (c) Rate limiter do framework
  por IP (janela fixa): login e cadastro 10/min, recuperação 5/15 min; excesso → 429 ProblemDetails
  com `Retry-After`. Valores em `AuthOptions`/configuração. (d) O cadastro com e-mail duplicado
  retorna 409 `email_already_registered`, conforme a spec (cenário 2 da US1), aceitando que revela
  e-mails cadastrados; o limite por IP mitiga varredura.
- **Rationale**: cumpre FR-006/FR-007/SC-009 sem fornecer sinal sobre existência de conta no login e
  na recuperação.
- **Alternatives considered**: mensagem distinta para conta bloqueada (revela existência);
  CAPTCHA (fora do escopo); fila de bloqueio por IP com armazenamento próprio (o limiter do framework
  basta no MVP). Atrás de proxy reverso é necessário configurar `ForwardedHeaders` para que o IP
  usado na partição seja o do cliente.

## Decision: Tenant, organização e dados de desenvolvimento

- **Decision**: `Organization.Id` é o `TenantId`. `ICurrentUser.TenantId` passa a ler somente o
  claim `tenant_id` (o fallback para `sub`/`org_id` da 001 é removido; o handler de Development já
  emite `tenant_id`). Sem FK de `Endpoints`/`EndpointGroups` para `Organizations`. Registros de
  desenvolvimento com tenant fictício ficam órfãos e inacessíveis, conforme assumido na spec.
- **Rationale**: preserva o contrato opaco de tenant da 001 e evita migração destrutiva.
- **Alternatives considered**: adicionar FK e limpar dados antigos (migração destrutiva, sem ganho
  de isolamento, que já é imposto por filtros e testes); manter fallback `sub` (permitiria que um
  token sem `tenant_id` herdasse o id do usuário como tenant).

## Decision: Frontend

- **Decision**: `AuthProvider` (Context) guarda `accessToken` (em memória) e o usuário; na carga chama
  `POST /auth/refresh` e, se bem-sucedido, `GET /auth/me`. `lib/http/client.ts` anexa o Bearer, e em
  401 executa um único refresh compartilhado (promessa única) e repete a requisição uma vez; falha →
  limpa a sessão e vai ao login. `RequireAuth` protege as rotas existentes e guarda o destino
  original; telas públicas redirecionam para a área autenticada se houver sessão. Com
  `VITE_DEV_AUTH=true` (apenas `import.meta.env.DEV`) o guard é ignorado, mantendo o fluxo de
  desenvolvimento atual. Formulários com React Hook Form + Zod espelhando as regras da spec.
- **Rationale**: renovação transparente (FR-022) com a menor superfície.
- **Alternatives considered**: renovar por temporizador (requisições ociosas e complexidade); biblioteca
  de autenticação de terceiros (desnecessária para um fluxo próprio).

## Decision: Testes de segurança

- **Decision**: nova fábrica de integração com JWT real e `IPasswordResetNotifier` coletor; as
  suítes da 001 que usam `TestAuthHandler` permanecem. Casos obrigatórios: cadastro/login/duplicidade,
  política de senha, 401 sem token e com token adulterado/expirado, refresh com rotação, reuso
  (revoga sessão), reuso dentro da tolerância, logout, redefinição de uso único e expirada com
  revogação de sessões, bloqueio de conta, rate limit, isolamento cruzado para cada operação de
  endpoints e grupos com tokens reais, cabeçalhos `X-Dev-*` sem efeito fora de Development, e contrato
  OpenAPI.
