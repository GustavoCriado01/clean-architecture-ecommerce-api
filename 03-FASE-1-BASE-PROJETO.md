# Fase 1 — Base do Projeto

## Objetivo

Criar a fundação técnica do backend.

Esta fase não deve implementar regras complexas de negócio ainda.

## Tarefas

- [x] Criar solution `Store.sln`
- [x] Criar projeto `src/Store.Api`
- [x] Criar projeto `src/Store.Application`
- [x] Criar projeto `src/Store.Domain`
- [x] Criar projeto `src/Store.Infrastructure`
- [x] Criar projeto `tests/Store.UnitTests`
- [x] Criar projeto `tests/Store.IntegrationTests`
- [x] Adicionar todos os projetos à solution
- [x] Configurar referências:
  - Api -> Application
  - Api -> Infrastructure
  - Application -> Domain
  - Infrastructure -> Application
  - Infrastructure -> Domain
  - UnitTests -> Domain/Application
  - IntegrationTests -> Api/Infrastructure/Application
- [x] Instalar pacotes NuGet iniciais
- [x] Criar Dockerfile
- [x] Criar docker-compose.yml
- [x] Configurar PostgreSQL
- [x] Configurar variáveis de ambiente
- [x] Configurar Swagger
- [x] Configurar Health Checks
- [x] Configurar endpoint `/health`
- [x] Rodar `dotnet build`

## Pacotes sugeridos

### Store.Api

- Swashbuckle.AspNetCore
- Microsoft.AspNetCore.Authentication.JwtBearer
- Microsoft.Extensions.Diagnostics.HealthChecks
- AspNetCore.HealthChecks.NpgSql
- Serilog.AspNetCore

### Store.Infrastructure

- Microsoft.EntityFrameworkCore
- Microsoft.EntityFrameworkCore.Design
- Npgsql.EntityFrameworkCore.PostgreSQL
- Azure.Storage.Blobs
- Serilog
- Microsoft.Extensions.Options.ConfigurationExtensions

### Store.Application

- FluentValidation
- AutoMapper ou Mapster
- MediatR, se escolhido
- Microsoft.Extensions.DependencyInjection.Abstractions

### Testes

- xUnit
- FluentAssertions
- Moq ou NSubstitute
- Microsoft.AspNetCore.Mvc.Testing
- Testcontainers.PostgreSql

## Critérios de aceite

- [x] A solution compila.
- [~] A API sobe localmente. (compila e está apta; execução real só após `docker compose up` com PostgreSQL)
- [~] Swagger abre. (configurado em Development; verificação visual pendente)
- [~] Docker Compose sobe PostgreSQL. (compose escrito; `docker compose up` ainda não executado)
- [x] API consegue ler configurações. (`appsettings.json` + `ConnectionStrings__DefaultConnection` via env)
- [~] Health check responde. (`/health`, `/health/ready`, `/health/live` mapeados; verificação em runtime pendente)
- [x] Não há regra de negócio implementada na API.
- [x] Arquivos criados são coerentes com Clean Architecture.

## Prompt para o Claude Code

```text
Leia este arquivo e implemente somente a Fase 1.

Antes de alterar arquivos, me mostre:
1. Os comandos que pretende executar
2. Os projetos que serão criados
3. Os pacotes NuGet iniciais
4. A estrutura final esperada

Depois de aprovado, implemente a Fase 1 e atualize os checklists.
```
