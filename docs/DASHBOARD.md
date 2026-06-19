# Dashboard executivo (Admin)

Painel administrativo com indicadores, gráficos e rankings. **Toda agregação é
feita no banco** (GROUP BY/SUM/COUNT/AVG); o frontend só renderiza. Uma única
chamada alimenta o dashboard inteiro.

## Endpoint

```
GET /api/dashboard?from={ISO}&to={ISO}     (AdminOnly)
```

Sem `from`/`to`, usa os **últimos 30 dias**. Retorna um único `DashboardDto`.

## Período

O filtro superior oferece presets (Hoje, Ontem, Últimos 7/30 dias, Este mês, Mês
passado, Este ano, Personalizado). O frontend resolve o preset para `from`/`to`
(UTC) e refaz a chamada. Tudo (cards e gráficos) atualiza junto.

## Como cada indicador é calculado

Âncora temporal: `Order.CreatedAt` (pagamentos usam `Payment.CreatedAt`).
"Pedidos pagos" = status **Paid, Preparing, AwaitingInvoice, InvoiceIssued,
Shipped, Delivered** (pago em diante).

| Indicador | Cálculo |
|---|---|
| **Receita** | `SUM(Order.Total)` dos pedidos pagos no período. |
| **Pedidos** | `COUNT` de pedidos criados no período (todos os status). |
| **Ticket médio** | Receita ÷ nº de pedidos pagos. |
| **Clientes** | `COUNT(DISTINCT CustomerId)` entre pedidos pagos. |
| **Comparativo (▲/▼)** | `(atual − anterior) / anterior × 100`. Período anterior = mesmo tamanho imediatamente antes. `null` quando não há base. |
| **Receita por dia/mês** | `GROUP BY` data (dia) ou ano+mês (quando o intervalo > ~92 dias). |
| **Pedidos por status** | `GROUP BY Status` (todos os pedidos do período). |
| **Top produtos** | `SelectMany(items)` dos pedidos pagos → `GROUP BY produto` → `SUM(qtd)`, `SUM(unitPrice×qtd)`. Top 10 por quantidade. SKU/imagem enriquecidos (≤10 lookups). |
| **Top categorias** | join item→produto→categoria → `GROUP BY categoria` → pedidos distintos, receita; participação = receita da categoria ÷ receita total. |
| **Pagamentos** | `GROUP BY Payment.Status` no período (Pendentes/Pagos/Reembolsados/Recusados). |
| **Estoque** | Catálogo + reservas ativas: baixo (disp. ≤ 5 e > 0), sem estoque (disp. ≤ 0), reservados (com reserva ativa), ativos. |
| **Cupons** | Pedidos pagos com cupom: utilizados (count), economia (`SUM(Discount)`), cupom mais usado. |
| **Top clientes** | `GROUP BY CustomerId` dos pedidos pagos → pedidos, `SUM(Total)`, `MAX(CreatedAt)`. Top 10 por total gasto. |

## Frontend (UX)

- Cards com título, valor, comparativo, tooltip (ícone ℹ explicando o cálculo),
  skeleton de carregamento e estado de erro elegante.
- Gráficos em **SVG próprio** (linha de receita + barras de status), sem
  dependência externa, paleta sóbria (uma cor de destaque).
- **Empty state** quando a loja não tem vendas no período.
- Botão **Atualizar** + **auto-refresh a cada 60s** (TanStack Query `refetchInterval`).

## Performance

Nenhuma listagem grande é carregada no cliente. As agregações pesadas (top
produtos/categorias/clientes, séries, status, pagamentos) rodam como SQL via EF.
O único conjunto materializado no servidor é o catálogo (id/stock/ativo) para os
KPIs de estoque — naturalmente pequeno.

## Fora do escopo (MVP)

- **Heatmap temporal** (dia da semana × hora). Documentado e postergado: exige
  `EXTRACT(dow/hour)` + matriz no front; será adicionado numa próxima iteração.
