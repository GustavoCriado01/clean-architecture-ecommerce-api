# Fase 8 — Documentação e Polish

## Objetivo

Finalizar o projeto para ficar apresentável, compreensível e útil como base profissional/portfólio.

## Status (2026-05-14)

**CONCLUÍDA.** README + 7 docs em `docs/` + `.env.example` consistente. Build verde (0 erros, 0 avisos). 310 testes verdes (244 unit + 66 integration).

| Item | Status |
|---|---|
| README.md | Concluído (157 linhas — stack, quick start, estrutura, env vars, status, links para docs) |
| docs/architecture.md | Concluído (Clean Architecture, agregados, VOs, fluxo de request, exceptions) |
| docs/database.md | Concluído (schema, índices, mapeamento de VOs, migrations, política em prod) |
| docs/api.md | Concluído (33 paths, policies, ProblemDetails, exemplos curl, erros típicos) |
| docs/authentication.md | Concluído (JWT HS256, claims, policies, anti-IDOR, DevAuthController, Swagger Bearer, env vars, limitações) |
| docs/testing.md | Concluído (pirâmide, NSubstitute, FluentAssertions, Testcontainers, PostgresFixture, CustomWebApplicationFactory, cuidados Docker) |
| docs/decisions.md | Concluído (19 ADRs cobrindo arquitetura, .NET 8, Postgres, sem MediatR, Mapster, FluentValidation, NSubstitute, Testcontainers, GUIDs únicos, migration fora do startup, ForwardedHeaders/AppInsights opt-in, Blob com provider switch, Key Vault documentado, Service Bus/Redis deferidos, VOs, domínio rico, coupon/preview em Carts) |
| docs/cloud-azure.md | Já existia da Fase 7 (11 seções) |
| .env.example | Concluído (typo da linha 3 corrigido: `docs/AZURE.md` → `docs/cloud-azure.md`) |
| Build final | Verde — 0 erros, 0 avisos, ~2,4 s, 6/6 projetos |
| Testes finais | 244 unit verdes (264 ms) + 66 integration verdes (6 s) |

## README

- [x] Descrever objetivo do projeto.
- [x] Listar stack.
- [x] Explicar arquitetura. (resumo + link para `docs/architecture.md`)
- [x] Explicar requisitos.
- [x] Explicar como rodar localmente.
- [x] Explicar como rodar com Docker.
- [x] Explicar migrations. (link para `docs/database.md`)
- [x] Explicar testes. (link para `docs/testing.md`)
- [x] Explicar variáveis de ambiente.
- [x] Explicar autenticação. (link para `docs/authentication.md`)
- [x] Explicar endpoints principais. (link para `docs/api.md`)
- [x] Explicar integrações externas. (cobertas em `architecture.md` seção "Serviços externos")
- [x] Explicar preparação para Azure. (link para `docs/cloud-azure.md`)

## Documentação técnica

Criar pasta:

```text
docs/
```

Arquivos:

- [x] docs/architecture.md
- [x] docs/database.md
- [x] docs/api.md
- [x] docs/authentication.md
- [x] docs/testing.md
- [x] docs/cloud-azure.md
- [x] docs/decisions.md

## Revisão de arquitetura

- [x] Verificar dependências entre projetos. (validado nas Fases 1–7 + documentado em `docs/architecture.md` seção "Camadas")
- [x] Garantir que Domain não depende de Infrastructure. (validado — `Store.Domain.csproj` sem ProjectReference para Infrastructure; ADR-001)
- [x] Garantir que Application não depende de Infrastructure. (validado — `Store.Application.csproj` só referencia `Store.Domain`)
- [x] Garantir que controllers estão finos. (controllers só orquestram; regra fica em handler + agregado)
- [x] Garantir que validações estão organizadas. (1 validator por command/query, chamado dentro do handler — ADR-006)
- [x] Garantir que regras de domínio estão no domínio. (entidades expõem métodos; sem setters públicos — ADR-018)
- [x] Remover abstrações inúteis. (sem MediatR, sem `IRepository<T>` genérico, sem service anêmico)
- [x] Remover código duplicado. (helpers consolidados em `IntegrationTestBase`, repositórios sem cópias)
- [x] Melhorar nomes. (nomes com vocabulário de domínio — `MarkAsPaid`, `AddItem`, `Calculate`)
- [~] Remover código morto. (sem passagem dedicada — 0 warnings no build sugere baixa incidência; pode ficar como polish opcional pós-projeto)

## Qualidade

- [~] Rodar `dotnet format`, se disponível. (opcional — não rodado nesta sessão)
- [x] Rodar `dotnet build`. (verde — 0 erros, 0 avisos)
- [x] Rodar `dotnet test`. (244 unit + 66 integration verdes)
- [x] Corrigir warnings relevantes. (0 avisos no build)
- [x] Revisar logs. (Serilog Console + `Enrich.FromLogContext` para CorrelationId — Fase 7)
- [x] Revisar mensagens de erro. (ProblemDetails RFC 7807 padronizado pelo `GlobalExceptionHandler`)
- [x] Revisar Swagger. (33 paths, Bearer schema, lock por endpoint protegido)
- [x] Revisar Docker Compose. (postgres + api + azurite sob profile)

## Critérios de aceite

- [x] Projeto compila.
- [x] Testes passam.
- [x] Docker sobe. (`docker compose up -d` validado desde Fase 1)
- [x] Swagger funciona. (33 paths validados em runtime na Fase 5)
- [x] README é suficiente para outro dev rodar o projeto.
- [x] Arquitetura está documentada.
- [x] Projeto está apresentável como portfólio.
- [x] `99-PROGRESSO.md` está atualizado.

## Evoluções opcionais (não bloqueiam o fechamento)

1. Inicializar repositório git e fazer commit inicial.
2. Adicionar `.editorconfig` + rodar `dotnet format`.
3. Workflow GitHub Actions (build + test em PR + main).
4. IaC mínimo (Bicep ou Terraform) para subir App Service + Postgres + Storage no Azure.
5. Endpoint `/api/auth/login` real (hoje só `dev-token`) + refresh tokens + password hashing.
6. Publicar Domain Events como Integration Events via Service Bus (ADR-015 trata como roadmap).
7. Cache de leitura (Redis) — Categorias/Produtos (ADR-016 trata como roadmap).
8. Testes de carga (k6 / NBomber).
9. Mutation testing (Stryker.NET).
10. Passagem dedicada de polish: `dotnet format` + revisão fina de código morto.

Detalhes e justificativas em `docs/decisions.md`.
