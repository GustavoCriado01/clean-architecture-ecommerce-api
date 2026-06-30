# Roadmap — Caminho para Produto Nota 10 (PME)

> Plano por fases para transformar a plataforma (engenharia ~9/10) em **produto comercial
> nota 10**. Prioridade por **impacto na venda** e **risco**. Ver `docs/product-readiness.md`
> (estado atual) e `docs/KNOWN-ISSUES.md` (pontas soltas detalhadas).

## Fase A — Bloqueadores comerciais (precisa antes de vender como loja operacional)

| Item | Por quê | Esforço |
|---|---|---|
| **Gateway de pagamento real** (Mercado Pago/Stripe) + **webhook ligado** com validação de assinatura e reprocessamento | Hoje `AlwaysApprove` aprova tudo; sem isso não se cobra de verdade. Risco financeiro. | Alto |
| **Frete real** (Correios/Melhor Envio) com cotação e geração de etiqueta | Cotação/prazo fictícios enganam o cliente. | Alto |
| **Fiscal/NF-e real** (ou posicionar explicitamente como "sem emissão fiscal") | Risco fiscal/legal se vendido como "emite nota". | Alto |
| **Checklist de produção de secrets** (env/Key Vault; nunca usar os dev defaults) | `admin123`/dev JWT key não podem ir para produção. | Baixo |
| **Smoke E2E dos fluxos de dinheiro** (compra→pagamento→pedido) | Garantir que o fluxo real não quebra. | Médio |

## Fase B — Produto profissional forte (eleva percepção de qualidade)

| Item | Impacto | Esforço |
|---|---|---|
| **Suíte E2E (Playwright)** dos fluxos críticos (`docs/testing/e2e-plan.md`) | Alto | Médio |
| **Code-splitting / lazy routes** no storefront e admin (bundle > 500 KB hoje) | Médio | Baixo |
| **2ª leva de logs** (e-mail/LGPD/flags/issues-alerts) + correlationId em entidades fora do HTTP | Médio | Médio |
| **Kill switch de e-mail efetivo** (hoje `Emails.*` é "Planejada") | Médio | Baixo |
| **Relatórios de gestão**: ticket médio, faturamento por período, curva ABC de produtos, margem | Alto | Médio |
| **Onboarding / setup wizard** (dados da loja, frete, pagamento, primeiro produto) | Alto | Médio |
| **Export LGPD do próprio titular** (art. 18) | Médio | Médio |
| **`Order.UpdatedAt` na UI do admin** (ordenar por "última atividade") | Baixo | Baixo |

## Fase C — Diferenciais premium para PME (justificam preço maior)

| Item | Impacto | Esforço |
|---|---|---|
| **Multi-loja / white-label** self-service (logo, cores, domínio) | Alto | Alto |
| **Automações de pós-venda** (recompra, pedido de avaliação, recuperação ativa) | Alto | Médio |
| **Alertas inteligentes** (queda de conversão, ruptura de estoque iminente, pico de falhas) | Alto | Médio |
| **Status page interna** (saúde de jobs/integrações/circuitos) | Médio | Médio |
| **Central de atendimento** ligada ao pedido (timeline + notas internas) | Alto | Médio |
| **Customização visual self-service** + templates prontos de loja | Médio | Médio |

## Fase D — Roadmap pós-venda (não trava a venda)

| Item | Observação |
|---|---|
| Integração ERP (Bling/Tiny) | Conector + mapeamento |
| Observabilidade externa (App Insights/OpenTelemetry/Loki/Datadog) | Só troca de sink; base pronta (ADR-049) |
| Denylist de JWT / refresh token persistido | Hoje JWT stateless curto |
| CMP/cookie banner + gestão granular de consentimento | LGPD avançado |
| Telefone anonimizado → coluna nullable | Migration de baixo risco |
| Marketplace de plugins / webhooks de saída | Extensibilidade |

## Critério de "nota 10"

Fase A 100% + Fase B ≥80% + pelo menos 2 itens da Fase C entregues, com E2E verde em CI e
documentação comercial completa (`product-readiness`, `roadmap`, `troubleshooting`, `business-rules`).
