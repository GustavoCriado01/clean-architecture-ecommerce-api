# Integração Melhor Envio — Melhorias futuras

> Backlog de evolução **fora do escopo da entrega inicial** (ADR-054).
> Plano: [`PLANO.md`](./PLANO.md) · Executado: [`EXECUTADO.md`](./EXECUTADO.md)

## Autenticação & contas
- **Multi-conta / multi-loja:** hoje conta única. Evoluir o modelo de credencial para N contas (marketplace, sub-lojas).
- **Rotação automática de keyring** do Data Protection e migração de secrets para um cofre externo (Azure Key Vault) na nuvem.
- **Revogação/health explícito do token** com alerta proativo antes da expiração do `refresh_token` (45d).

## Cotação
- **Cache de cotação** por (CEP destino + volume/peso) com TTL curto, reduzindo chamadas e latência.
- **Seleção de serviço por regra de negócio** (mais barato × mais rápido × transportadora preferida) configurável no Admin.
- **Múltiplas opções de frete no checkout** (cliente escolhe a transportadora), em vez de uma única cotação.
- **Dimensões/peso reais por produto** (cadastro de `Package` por SKU) em vez de estimativa por quantidade.

## Envio & operação
- **Webhook do Melhor Envio** para status de postagem/entrega (hoje: rastreio ativo/polling). Requer endpoint público estável (homologação).
- **Impressão em lote** de etiquetas e fechamento de coleta.
- **Reprocessamento automático** de envios que falharam na geração (retry com backoff + fila).
- **Reconciliação financeira** dos custos de frete Melhor Envio × valores cobrados (integrar ao módulo de reconciliação existente, ADR-042).

## Ambiente & entrega
- **Ambiente de homologação com URL fixa** (`https://...`) — encerra a limitação do quick tunnel (URL muda a cada restart).
- **Alternância sandbox↔produção** por configuração validada, com checklist de go-live.
- **Observabilidade dedicada:** métricas de latência/erro por endpoint Melhor Envio e dashboard de saúde da integração.

## Frontend
- Tela de **configuração de origem/remetente** e serviços habilitados no Admin.
- **Preview de prazo/custo por transportadora** na vitrine com escolha do cliente.
