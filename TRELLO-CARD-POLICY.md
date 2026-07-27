# 🎫 Política de Cards — Toda alteração precisa estar atrelada a um card

> **Regra de ouro:** nenhuma alteração de código entra neste repositório sem estar vinculada a um
> card do Trello — seja um card **já existente** ou um **novo** criado antes de começar.
>
> Board: **Loja Virtual** — https://trello.com/b/dxF9h0hs/loja-virtual
> Listas: **A fazer** → **Em andamento** → **Concluído**

Vale para o assistente (Claude Code) e para trabalho manual. Se o conector do Trello **não** estiver
disponível na sessão, avise e pare — **nunca** invente que criou ou moveu um card.

---

## 1. Quando esta política se aplica

**Aplica-se** a qualquer pedido que resulte em mudança de arquivo versionado: código, migration,
configuração, teste, documentação, script ou infraestrutura.

**Não se aplica** a: perguntas, leitura/exploração de código, análise, execução de testes sem
alteração, e comandos de diagnóstico.

---

## 2. Fluxo obrigatório

1. **Classificar** o pedido como **FEATURE** (novo comportamento) ou **FIX** (correção de algo que
   deveria funcionar). Refatoração e polish entram como FIX; nova capacidade entra como FEATURE.

2. **Procurar um card existente antes de criar um novo.** Use `trelloSearch` (`search_cards`) ou
   `trelloReadCard` (`list_by_board`) no board Loja Virtual. Se o trabalho pedido já é o escopo de um
   card em **A fazer**, use esse card — não duplique. Só crie um card novo quando nada cobrir o pedido.
   - Se o pedido é *parte* de um card grande, marque o item correspondente no checklist dele em vez de
     abrir um card irmão.

3. **Apresentar o plano no chat e aguardar aprovação explícita** ("pode ir"). Nada de código antes disso.

4. Ao ser aprovado, **mover o card para "Em andamento"** (`trelloWriteCard` action `move`).

5. **Desenvolver** respeitando a Clean Architecture existente: Domain sem dependência de EF/ASP.NET,
   regra de negócio fora dos controllers, invariantes no domínio, sem quebrar o contrato REST consumido
   pelo storefront e pelo admin-panel. Secrets sempre por variável de ambiente.

6. **Testar** — `dotnet build` e `dotnet test` (unit + integração relevantes). Só é "concluído" com
   tudo verde. Se houver migration, gerar **e aplicar** em dev.

7. **Fechar:** mover o card para **Concluído**, acrescentar a data na descrição
   (`**Concluído em:** AAAA-MM-DD`), marcar os itens do checklist e resumir no chat o que foi feito +
   o link do card. Atualizar `99-PROGRESSO.md` e `02-CHECKLIST-GERAL.md` como já era regra.

---

## 3. Anatomia de um card

Todo card criado deve seguir este padrão.

### Título
`[FEATURE] <descrição curta>` ou `[FIX] <descrição curta>`

O prefixo é obrigatório — é ele que separa feature de correção na leitura rápida do board.

### Descrição
Primeira linha sempre com o responsável e, quando aplicável, prioridade, referências e data:

```markdown
**Responsável:** Gustavo Lira · **Prioridade:** ALTA · **Ref.:** ADR-0XX · docs/arquivo.md

**Problema:** o que está errado hoje / o que falta e por quê.

**Escopo técnico:** camadas afetadas (Domain / Application / Infrastructure / Api / Worker),
migration necessária, impacto no contrato REST e efeito em flags ou integrações externas.
```

Ao concluir, acrescentar `**Concluído em:** AAAA-MM-DD` na primeira linha.

### Etiquetas (sempre duas)

**Prioridade — obrigatória, uma por card:**

| Cor | Significado | Critério |
|---|---|---|
| 🟢 Verde | Prioridade baixa | Não bloqueia nada; melhoria ou débito técnico |
| 🟡 Amarelo | Prioridade média | Impacta qualidade, valor percebido ou operação |
| 🔴 Vermelho | Prioridade alta | Bloqueia venda, envolve dinheiro, segurança ou dado do cliente |

**Tipo — obrigatória, uma por card:**

| Cor | Significado |
|---|---|
| 🔵 Azul | FEATURE |
| 🟠 Laranja | FIX |

### Checklist
Todo card de feature (e todo fix não-trivial) leva um checklist chamado **"Etapas"** com os passos
concretos até a conclusão — normalmente entre 4 e 6 itens, cobrindo domínio/aplicação, persistência,
API, frontend quando houver, testes e documentação.

### Responsável
Atribuir **Gustavo Lira** ao card.

> ⚠️ **Limitação conhecida:** o conector Trello usado pelo assistente **não expõe atribuição de
> membro**. Enquanto isso, a linha `**Responsável:** Gustavo Lira` na descrição é o registro oficial,
> e a atribuição real é feita manualmente no Trello.

---

## 4. Referência técnica do board

Identificadores para uso com as ferramentas do MCP (`trelloWriteCard`, `trelloWriteChecklist`,
`trelloReadCard`, `trelloReadList`, `trelloSearch`):

```
Workspace   6a5d827caf9656e55c145562
Board       6a5d8ebdc84124eb06b5b3ae   (Loja Virtual)

Listas
  A fazer        6a5d8ebdc84124eb06b5b3c4
  Em andamento   6a5d8ebdc84124eb06b5b3c5
  Concluído      6a5d8ebdc84124eb06b5b3c6

Etiquetas
  verde     6a5d8ebdc84124eb06b5b3cb   prioridade baixa
  amarelo   6a5d8ebdc84124eb06b5b3cc   prioridade média
  vermelho  6a5d8ebdc84124eb06b5b3ce   prioridade alta
  azul      6a5d8ebdc84124eb06b5b3d0   FEATURE
  laranja   6a5d8ebdc84124eb06b5b3cd   FIX
```

Os IDs completos são ARIs no formato
`ari:cloud:trello::<tipo>/workspace/<workspaceId>/<objectId>`.

As etiquetas do board estão **sem nome** (só cor) — o conector não permite renomeá-las. Vale nomear
manualmente no Trello para o board ficar autoexplicativo.

---

## 5. Regras de segurança do fluxo

- **Uma tarefa = um card.** Não agrupar mudanças não relacionadas.
- **Sem aprovação, nada é desenvolvido** — o card fica em *A fazer*.
- **Nunca mover para Concluído algo que não passou nos testes.** Se falhou e não deu para corrigir,
  relatar honestamente e manter o card em *Em andamento*.
- **Bug encontrado durante outra tarefa** vira card próprio em *A fazer*; não se resolve de carona,
  a menos que bloqueie a tarefa atual (e aí se registra no card em andamento).
- **Card sem etiqueta de prioridade ou sem tipo é card incompleto** — corrigir antes de seguir.
