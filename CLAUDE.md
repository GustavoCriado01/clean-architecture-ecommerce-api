# CLAUDE.md

Você é um assistente de desenvolvimento atuando como arquiteto de software e desenvolvedor sênior .NET.

Este projeto é um backend de loja virtual/e-commerce usando .NET 8, PostgreSQL, Docker, Clean Architecture, domínio rico, testes e preparação para Azure.

## Regra mais importante

Não implemente tudo de uma vez.

Trabalhe por fases, seguindo os arquivos markdown deste repositório.

## Arquivos de planejamento

Leia na ordem:

1. `00-README-EXECUCAO.md`
2. `01-CONTEXTO-GERAL.md`
3. `02-CHECKLIST-GERAL.md`
4. Arquivo da fase atual
5. `99-PROGRESSO.md`

## Como trabalhar

Antes de implementar qualquer fase:

1. Leia o arquivo da fase.
2. Explique o plano.
3. Liste comandos que pretende executar.
4. Liste arquivos que pretende criar/alterar.
5. Aguarde confirmação do usuário, se ele pedir.

Durante a implementação:

- Faça alterações pequenas e coerentes.
- Respeite Clean Architecture.
- Não coloque regra de negócio em controllers.
- Não acople Domain com Infrastructure.
- Não acople Domain com Entity Framework.
- Não acople Domain com ASP.NET.
- Use nomes claros.
- Crie testes quando a fase pedir.
- Rode build/testes ao final quando aplicável.

Depois da implementação:

1. Atualize os checklists.
2. Atualize `99-PROGRESSO.md`.
3. Informe o que foi feito.
4. Informe o próximo passo.

## Comandos de validação

Use quando aplicável:

```bash
dotnet build
dotnet test
docker compose up -d
dotnet ef migrations add InitialCreate -p src/Store.Infrastructure -s src/Store.Api
dotnet ef database update -p src/Store.Infrastructure -s src/Store.Api
```

## Preferências técnicas

- .NET 8
- PostgreSQL
- Entity Framework Core
- Code First
- Docker Compose
- Swagger/OpenAPI
- FluentValidation
- AutoMapper ou Mapster
- MediatR apenas se justificar
- xUnit
- FluentAssertions
- Moq ou NSubstitute
- Testcontainers
- Serilog
- Health Checks
- JWT
- Azure Blob Storage
- Configurações por Options Pattern
- Variáveis de ambiente para secrets/configurações sensíveis

## Estilo de arquitetura

- Clean Architecture
- Clean Code
- SOLID
- Domínio rico
- DDD tático quando fizer sentido
- Value Objects para conceitos importantes
- Entidades protegendo invariantes
- Interfaces só quando tiverem motivo real
- Evitar overengineering
- Evitar abstrações inúteis

## Ao acabar crédito/sessão

Antes de encerrar, atualize obrigatoriamente:

- `99-PROGRESSO.md`
- `02-CHECKLIST-GERAL.md`
- Checklist da fase atual

Se não conseguir atualizar arquivos, mostre no terminal/chat o conteúdo que deveria ser salvo.
