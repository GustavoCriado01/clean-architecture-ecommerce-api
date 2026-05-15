# Plano de Execução — Backend E-commerce .NET 8

Este pacote foi criado para orientar o Claude Code na construção incremental de um backend dockerizado para loja virtual usando .NET 8, PostgreSQL, Clean Architecture, domínio rico, testes e preparação para Azure.

## Como usar

Coloque todos estes arquivos `.md` na raiz do repositório do projeto.

Depois rode:

```bash
claude
```

E comece com:

```text
Leia o arquivo 00-README-EXECUCAO.md e o arquivo 01-CONTEXTO-GERAL.md. Depois leia 02-CHECKLIST-GERAL.md e me diga qual é a primeira tarefa pendente.
```

Sempre que finalizar uma etapa, peça:

```text
Atualize o arquivo 99-PROGRESSO.md com o que foi concluído, arquivos criados, decisões tomadas, comandos executados e próximos passos.
```

## Ordem recomendada

1. 01-CONTEXTO-GERAL.md
2. 02-CHECKLIST-GERAL.md
3. 03-FASE-1-BASE-PROJETO.md
4. 04-FASE-2-DOMINIO-RICO.md
5. 05-FASE-3-APPLICATION.md
6. 06-FASE-4-INFRASTRUCTURE.md
7. 07-FASE-5-API.md
8. 08-FASE-6-TESTES.md
9. 09-FASE-7-CLOUD-AZURE.md
10. 10-FASE-8-DOCUMENTACAO-POLISH.md
11. 99-PROGRESSO.md

## Regra principal

Não implementar tudo de uma vez.

A cada fase:

- Ler o arquivo da fase.
- Propor plano.
- Implementar em pequenos passos.
- Rodar build/testes quando aplicável.
- Atualizar checklists.
- Atualizar 99-PROGRESSO.md.

## Prompt inicial sugerido

```text
Você está atuando como arquiteto de software e desenvolvedor sênior .NET.

Leia os arquivos markdown deste repositório, começando por 00-README-EXECUCAO.md, 01-CONTEXTO-GERAL.md e 02-CHECKLIST-GERAL.md.

Não implemente nada ainda.

Primeiro me apresente:
1. O entendimento do projeto
2. A arquitetura proposta
3. A ordem de execução
4. A primeira fase que será implementada
5. Os riscos técnicos que você enxerga
```
