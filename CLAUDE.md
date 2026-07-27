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

---

## 🎫 Ticket-Driven Development (Trello via MCP) — Regras de Ouro

> **Toda alteração de código precisa estar atrelada a um card** — existente ou novo. Sem card, não se
> escreve código. A política completa está em **[`TRELLO-CARD-POLICY.md`](./TRELLO-CARD-POLICY.md)**:
> leia esse arquivo antes de criar ou mover qualquer card.
>
> Board **Loja Virtual** (https://trello.com/b/dxF9h0hs/loja-virtual), listas
> **A fazer** → **Em andamento** → **Concluído**. Se o conector do Trello **não** estiver disponível na
> sessão, avise o usuário e **não invente** que criou/moveu cards — pare e peça a conexão.

Resumo do fluxo, para todo pedido que implique **mudança de código**:

1. **Classificar** como **FEATURE** ou **FIX**.
   - Perguntas, exploração de código, dúvidas e leitura **não** disparam este fluxo.
2. **Procurar card existente** no board (`trelloSearch` / `trelloReadCard`). Só criar um novo se nada
   cobrir o pedido — se for parte de um card maior, marcar o item no checklist dele.
3. **Criar o card** em **A fazer** quando necessário, seguindo a anatomia da política:
   - Título prefixado por `[FEATURE]` ou `[FIX]`.
   - Descrição com `**Responsável:** Gustavo Lira`, prioridade e **escopo técnico**: camadas afetadas
     (Domain / Application / Infrastructure / Api / Worker), migration necessária, impacto no contrato
     REST consumido pelos frontends e efeito em feature flags ou integrações externas.
   - **Duas etiquetas:** prioridade (🟢 baixa · 🟡 média · 🔴 alta) + tipo (🔵 FEATURE · 🟠 FIX).
   - **Checklist "Etapas"** com os passos até a conclusão.
4. **Apresentar o plano de execução no chat** e **aguardar aprovação explícita** ("pode ir").
   Não escrever código antes disso.
5. Ao ser aprovado, **mover o card para Em andamento**.
6. **Desenvolver** o código C#/.NET respeitando a Clean Architecture existente, sem quebrar o contrato
   REST consumido pelos frontends (storefront/admin).
7. **Testar**: `dotnet build` e `dotnet test` (unit + integração relevantes). Só é "concluído" com testes verdes.
8. Ao finalizar, **mover o card para Concluído**, registrar `**Concluído em:** AAAA-MM-DD` na descrição,
   marcar o checklist e resumir no chat o que foi feito + link do card.

**Regras de segurança do fluxo:**
- Uma tarefa = um card. Não agrupar mudanças não relacionadas.
- Sem aprovação → o card fica em **A fazer** e nada é desenvolvido.
- Se o teste falhar e não der pra corrigir, **relatar honestamente** e manter o card em **Em andamento** — nunca mover pra Concluído algo que não passou.
- Bug achado durante outra tarefa vira card próprio; não se resolve de carona.
