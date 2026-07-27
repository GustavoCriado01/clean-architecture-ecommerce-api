# Contexto Geral do Projeto

## Objetivo

Criar um backend profissional para uma loja virtual/e-commerce usando .NET 8.

O backend será consumido por um frontend separado, então deve expor uma API REST clara, documentada, segura e testável.

## Stack base

- .NET 8
- ASP.NET Core Web API
- PostgreSQL
- Entity Framework Core
- Code First
- Docker
- Docker Compose
- Clean Architecture
- Clean Code
- SOLID
- Rich Domain Model
- FluentValidation
- AutoMapper ou Mapster
- MediatR, se fizer sentido
- Swagger/OpenAPI
- JWT Authentication
- xUnit
- FluentAssertions
- Moq ou NSubstitute
- Testcontainers
- Serilog
- Health Checks
- Azure Blob Storage
- Preparação para Azure

## Estrutura esperada

```text
src/
  Store.Api/
  Store.Application/
  Store.Domain/
  Store.Infrastructure/
  Store.SharedKernel/        # opcional

tests/
  Store.UnitTests/
  Store.IntegrationTests/
```

## Princípios obrigatórios

- Não colocar regra de negócio em controllers.
- Não acoplar domínio com Entity Framework.
- Não acoplar domínio com ASP.NET.
- Não acoplar domínio com Azure, banco, HTTP ou serviços externos.
- Usar entidades ricas.
- Usar Value Objects quando fizer sentido.
- Usar validações de entrada na Application/API.
- Usar regras invariantes dentro do domínio.
- Criar testes para regras importantes.
- Criar migrations Code First.
- Rodar com Docker Compose.
- Preparar para deploy em cloud.

## Comandos principais esperados

```bash
dotnet build
dotnet test
docker compose up -d
dotnet ef migrations add InitialCreate -p src/Store.Infrastructure -s src/Store.Api
dotnet ef database update -p src/Store.Infrastructure -s src/Store.Api
```

## Abordagem incremental

Este projeto deve ser criado por fases.

Não tentar criar o sistema completo em uma única resposta.

Ao terminar cada fase, atualizar:

- Checklist da fase
- 02-CHECKLIST-GERAL.md
- 99-PROGRESSO.md
