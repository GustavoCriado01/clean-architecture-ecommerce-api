# Progresso do Projeto

Este arquivo deve ser atualizado sempre que uma sessão do Claude Code terminar ou quando os créditos acabarem.

Objetivo: permitir continuar exatamente de onde parou.

---

## Estado atual

```text
Status geral:        Fase 8 — Documentação e Polish CONCLUÍDA (2026-05-14).
Fase atual:          Todas as 8 fases do plano original CONCLUÍDAS.
Próxima fase:        Não há próxima fase de plano. Evoluções opcionais listadas adiante.
Última atualização:  2026-05-14 (fechamento da Fase 8).
Último comando:      dotnet test tests/Store.IntegrationTests/Store.IntegrationTests.csproj --nologo
Build Store.sln:     SUCESSO — 0 erros, 0 avisos, ~2,4 s, 6/6 projetos.
Testes unitários:    244 / 244 aprovados (264 ms).
Testes integrados:   66 / 66 aprovados (~6 s).
Total de testes:     310 verdes.
Swagger:             33 paths (inalterado).
Repositório git:     NÃO inicializado (sem `.git` na raiz — evolução opcional).
```

---

## Fechamento da Fase 8 (2026-05-14)

A auditoria anterior (mesma data, mais cedo) identificou que a Fase 8 estava PARCIAL. Esta sessão completou o escopo mínimo aprovado:

### Entregue nesta sessão

- **`docs/authentication.md`** (novo) — JWT HS256, claims emitidas, perfis Admin/Customer, policies `AdminOnly`/`CustomerOrAdmin`, anti-IDOR com exemplo de código, `DevAuthController`, Swagger Bearer, env vars (`Jwt__Key/Issuer/Audience/ExpirationMinutes`), limitações atuais (sem login real, sem refresh, sem 2FA), próximos passos opcionais.
- **`docs/testing.md`** (novo) — estratégia piramidal, contagens (244 + 66 = 310), versões dos pacotes (xUnit 2.4.2, NSubstitute 5.3.0, FluentAssertions 6.12.1, Testcontainers.PostgreSql 3.10.0, Mvc.Testing 8.0.10), `PostgresFixture`, `CustomWebApplicationFactory`, `IntegrationCollection`, `AuthTokenHelper`, `IntegrationTestBase`, política de GUIDs únicos no lugar de Respawn, comandos para rodar e cuidados com Docker (8 itens).
- **`docs/decisions.md`** (novo) — 19 ADRs estilo `contexto → opções → escolha → consequências`: Clean Architecture, .NET 8, Postgres + EF Code First, sem MediatR, Mapster, FluentValidation no handler, NSubstitute, Testcontainers, GUIDs únicos, migration fora do startup, ForwardedHeaders opt-in, App Insights opt-in, Blob com provider switch, Key Vault apenas documentado, Service Bus deferido, Redis deferido, Value Objects, domínio rico, `coupon/preview` em Carts.
- **`.env.example`** (alterado) — linha 3 corrigida (`docs/AZURE.md` → `docs/cloud-azure.md`).
- **`02-CHECKLIST-GERAL.md`** (alterado) — Fase 8 marcada como CONCLUÍDA.
- **`10-FASE-8-DOCUMENTACAO-POLISH.md`** (alterado) — status final + escopo dos 7 docs + critérios de aceite todos marcados.
- **`99-PROGRESSO.md`** (este arquivo) — estado final do projeto.

### Não tocado (regras da sessão)

- `src/**` — nenhum arquivo alterado.
- `tests/**` — nenhum arquivo alterado.
- `Dockerfile`, `docker-compose.yml`, `Store.sln` — não modificados.
- Nenhum pacote NuGet adicionado.
- Git não inicializado.

---

## Resultado do build / testes (2026-05-14, sessão de fechamento)

### Build

```
Compilação com êxito.
    0 Aviso(s)
    0 Erro(s)
Tempo Decorrido 00:00:02.37
```

6/6 projetos: Domain, Application, Infrastructure, Api, UnitTests, IntegrationTests.

### Testes unitários

```
Aprovado!  – Com falha: 0, Aprovado: 244, Ignorado: 0, Total: 244, Duração: 264 ms
```

### Testes de integração

```
Aprovado!  – Com falha: 0, Aprovado: 66, Ignorado: 0, Total: 66, Duração: 6 s
```

Total: **310 testes verdes**.

---

## Histórico — Resumo por fase

| Fase | Descrição | Status | Notas |
|---|---|---|---|
| 1 | Base do Projeto | Concluída | Solution, 4 src + 2 tests, EF Core, Swagger, Health, Docker Compose |
| 2 | Domínio Rico | Concluída | Agregados Product/Category/Customer/Cart/Order/Payment/Coupon + 4 VOs |
| 3 | Application | Concluída | Commands/Queries/Handlers/Validators sem MediatR, Mapster, DI por reflexão |
| 4 | Infrastructure | Concluída (2026-05-10) | DbContext, 7 repos, UoW, ViaCep, Storage Local/Blob, Payment fake; migration `InitialCreate` aplicada num Postgres real |
| 5 | API | Concluída (2026-05-10) | 7 controllers + DevAuth + GlobalExceptionHandler + JWT + Swagger + CORS + ProblemDetails; 33 paths |
| 6 | Testes | Concluída (2026-05-12) | 244 unit + 66 integration verdes |
| 7 | Cloud/Azure | Concluída (2026-05-12) | App Service/Container Apps, SSL Postgres, Blob/Azurite, App Insights opt-in, CorrelationId, health checks cloud-ready; Service Bus/Redis deferidos; Key Vault documentado |
| 8 | Documentação e Polish | Concluída (2026-05-14) | README + 7 docs em `docs/` + `.env.example` consistente; build/testes finais verdes |

---

## Arquivos criados / modificados (panorama final)

```text
# Raiz
README.md                        — Fase 8
00-README-EXECUCAO.md            — plano original
01-CONTEXTO-GERAL.md             — plano original
02-CHECKLIST-GERAL.md            — atualizado em todas as fases; Fase 8 fechada em 2026-05-14
03-FASE-1-...md → 10-FASE-8-...md — atualizados ao fim de cada fase
99-PROGRESSO.md                   — atualizado ao fim de cada fase; estado final 2026-05-14
CLAUDE.md                         — instruções de execução
.env.example                      — Fase 7; typo corrigido na Fase 8
.gitignore, .dockerignore         — Fase 1
docker-compose.yml                — postgres + api + azurite (profile)
Dockerfile                        — multi-stage, EXPOSE 8080
Store.sln                         — solution com 6 projetos

# src/
src/Store.Domain/**               — agregados, VOs, eventos, exceptions
src/Store.Application/**          — commands, queries, handlers, validators, abstrações
src/Store.Infrastructure/**       — DbContext, configurations, 7 repos, UoW, ViaCep, Storage, Payment
src/Store.Api/**                  — controllers (7), Auth (Jwt, DevAuth, CurrentUser), ExceptionHandling, Middleware (CorrelationId), Settings, Program.cs, appsettings (Dev/Prod)

# tests/
tests/Store.UnitTests/**          — 244 testes (Domain + Application)
tests/Store.IntegrationTests/**   — 66 testes (Api + Persistence) + Infrastructure (PostgresFixture, CustomWebAppFactory, AuthTokenHelper, IntegrationTestBase, Fakes/ZipCode, IntegrationCollection)

# docs/
docs/architecture.md              — Fase 8
docs/database.md                  — Fase 8
docs/api.md                       — Fase 8
docs/authentication.md            — Fase 8 (sessão de fechamento)
docs/testing.md                   — Fase 8 (sessão de fechamento)
docs/decisions.md                 — Fase 8 (sessão de fechamento, 19 ADRs)
docs/cloud-azure.md               — Fase 7
```

---

## Pacotes NuGet (panorama final)

| Pacote | Versão | Projeto | Fase |
|---|---|---|---|
| `Microsoft.EntityFrameworkCore.Design` | 8.0.x | Store.Api | 1 |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 8.0.x | Store.Infrastructure | 1 |
| `Swashbuckle.AspNetCore` | 6.x | Store.Api | 1 |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 8.0.x | Store.Api | 5 |
| `FluentValidation.DependencyInjectionExtensions` | 11.x | Store.Application | 3 |
| `Mapster` | 7.x | Store.Application | 3 |
| `Serilog.AspNetCore` | 8.x | Store.Api | 1 |
| `AspNetCore.HealthChecks.NpgSql` | 8.x | Store.Api | 1 |
| `Azure.Storage.Blobs` | 12.x | Store.Infrastructure | 4 |
| `Microsoft.ApplicationInsights.AspNetCore` | 2.22.0 | Store.Api | 7 |
| `AspNetCore.HealthChecks.Azure.Storage.Blobs` | 8.0.1 | Store.Api | 7 |
| `xunit`, `xunit.runner.visualstudio` | 2.4.2 / 2.4.5 | tests | 1/6 |
| `FluentAssertions` | 6.12.1 | tests | 6 |
| `NSubstitute` | 5.3.0 | UnitTests | 6 |
| `Microsoft.AspNetCore.Mvc.Testing` | 8.0.10 | IntegrationTests | 6 |
| `Testcontainers.PostgreSql` | 3.10.0 | IntegrationTests | 6 |
| `coverlet.collector` | 6.0.0 | tests | 6 |

**Nenhum pacote adicionado na Fase 8.** Detalhes em `docs/decisions.md`.

---

## Variáveis de ambiente (matriz)

| Variável | Obrigatória? | Origem | Exemplo |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | sim | App Service / Container Apps | `Production` |
| `ASPNETCORE_URLS` | sim | App Service / Container Apps | `http://+:8080` |
| `WEBSITES_PORT` | App Service container | App Service config | `8080` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | recomendado | App config | `true` |
| `ConnectionStrings__DefaultConnection` | sim | Key Vault | `...SslMode=Require...` |
| `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpirationMinutes` | sim/parcial | Key Vault / App config | — |
| `Cors__AllowedOrigins__0..N` | sim em prod | App config | `https://meu-front.exemplo.com` |
| `Storage__Provider` | sim | App config | `AzureBlob` |
| `Storage__AzureConnectionString` | sim em prod | Key Vault | `DefaultEndpointsProtocol=...` |
| `Storage__AzureContainer` / `Storage__PublicBaseUrl` | opcional | App config | — |
| `ApplicationInsights__ConnectionString` / `APPLICATIONINSIGHTS_CONNECTION_STRING` | opcional | App Insights | `InstrumentationKey=...` |
| `Shipping__*`, `PaymentGateway__Mode`, `ViaCep__*` | opcional | App config (com defaults) | — |

Detalhamento completo em `docs/cloud-azure.md` seção 2 e em `docs/authentication.md`.

---

## Comandos executados (sessão de fechamento 2026-05-14)

```bash
dotnet build Store.sln --nologo
# → 0 erros, 0 avisos, 6/6 projetos, ~2,4 s

dotnet test tests/Store.UnitTests/Store.UnitTests.csproj --nologo
# → 244 / 244 verdes, 264 ms

dotnet test tests/Store.IntegrationTests/Store.IntegrationTests.csproj --nologo
# → 66 / 66 verdes, ~6 s
```

Observação ambiental: pacote `dotnet` do Ubuntu 24.04 tem host (`/usr/lib/dotnet`) e SDK (`/usr/share/dotnet`) em paths separados, o que impede o binário default de encontrar SDKs. Workaround montado em `/tmp/dotnet-fix` com links simbólicos — apenas para esta sessão; nenhuma mudança no repositório.

---

## Pendências importantes (panorama final)

- [x] Criar solution.
- [x] Criar projetos.
- [x] Configurar Docker.
- [x] Configurar PostgreSQL.
- [x] Configurar EF Core.
- [x] Criar Domínio (Fase 2).
- [x] Criar Application (Fase 3).
- [x] Criar Infrastructure (Fase 4).
- [x] Criar API (Fase 5).
- [x] Criar Testes (Fase 6).
- [x] Preparar Cloud/Azure (Fase 7).
- [x] Documentação e Polish (Fase 8 — fechada em 2026-05-14).

**Todas as 8 fases do plano original concluídas.**

---

## Recomendações opcionais futuras (não implementar agora)

Listadas em `10-FASE-8-DOCUMENTACAO-POLISH.md` e `docs/decisions.md`. Resumo:

### Polish técnico
1. Inicializar repositório git e fazer commit inicial.
2. Adicionar `.editorconfig` + rodar `dotnet format`.
3. Passagem dedicada de revisão de código morto.

### CI/CD e operação
4. Workflow GitHub Actions: `dotnet restore + build + test` em PR e push para `main`.
5. Workflow separado para Docker build + push (ACR) quando deploy real for habilitado.
6. IaC mínimo (Bicep ou Terraform) — App Service Plan + App Service for Linux Container, Azure Database for PostgreSQL Flexible Server, Storage Account com container `uploads`, Key Vault, Application Insights.
7. Pipeline de migration: `dotnet ef database update` antes do rollout (gate no CD).

### Funcionalidades de auth
8. `/api/auth/login` real com password hashing (`PasswordHasher<TUser>` ou Argon2).
9. Refresh tokens persistidos (tabela própria) com rotação e revogação.
10. Integração com Azure AD / Entra ID / Auth0 / IdentityServer (JWKS, RS256).
11. 2FA / MFA opt-in.
12. Password reset / e-mail de verificação.

### Domínio / integrações
13. Publicar Domain Events como Integration Events via Azure Service Bus (ADR-015 lista candidatos: `OrderCreated`, `PaymentApproved`, `StockChanged`).
14. Cache de leitura (Redis) para Categorias / Produto por ID (ADR-016).
15. Webhook outbound para confirmação de pagamento.
16. Idempotência em `POST` (header `Idempotency-Key`).

### Qualidade
17. Testes de carga (k6 ou NBomber).
18. Mutation testing (Stryker.NET).
19. Snapshot testing do Swagger (verificar contrato estável entre PRs).
20. Cobertura mínima configurada no CI (coverlet → Codecov ou similar).

Nenhuma destas recomendações é necessária para considerar o projeto concluído.

---

## Prompt para retomar (caso uma evolução opcional seja priorizada)

```text
Leia 99-PROGRESSO.md e identifique qual evolução opcional foi pedida (lista em "Recomendações opcionais futuras").

Antes de implementar:
1. Confirme exatamente quais arquivos vão mudar ou ser criados.
2. Identifique se a mudança afeta src/ ou só infra/docs/CI.
3. Estime risco (testes podem ficar vermelhos? algum pacote novo?).
4. Aguarde aprovação.

Depois:
- Implementar com escopo mínimo.
- Rodar dotnet build + dotnet test.
- Atualizar este arquivo com o que foi entregue.
```

---

## Prompt para atualizar este arquivo

```text
Atualize o arquivo 99-PROGRESSO.md com:
1. Fase atual
2. Tarefas concluídas
3. Tarefas pendentes
4. Arquivos criados/modificados
5. Comandos executados
6. Resultado do build
7. Resultado dos testes, se executados
8. Resultado da subida da API, se verificada
9. Problemas encontrados
10. Decisões técnicas tomadas
11. Próximos passos
```
