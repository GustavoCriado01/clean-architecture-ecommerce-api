# Exportação de Dados no Admin (ADR-047)

Permite ao Admin baixar **CSV** e **XLSX** de **Pedidos, Clientes e Produtos**, respeitando filtros,
RBAC, LGPD, limites e auditoria. Exportação **síncrona** na v1 (clica e baixa).

## Endpoints

| VERB | Path | Permissão | Descrição |
|---|---|---|---|
| GET | `/api/admin/exports/orders?format=csv\|xlsx&dateFrom&dateTo&status&customerId&orderNumber` | `ExportOrders` | Pedidos. **Período obrigatório** (`dateFrom`+`dateTo`). |
| GET | `/api/admin/exports/customers?format=csv\|xlsx&search&scope&anonymized&marketing&dateFrom&dateTo` | `ExportCustomers` | Clientes. |
| GET | `/api/admin/exports/products?format=csv\|xlsx&term&categoryId&isActive&scope&lowStock&lowStockThreshold` | `ExportProducts` | Produtos. |

`format` é allowlist (`csv`/`xlsx`); inválido → 400. Retorna o arquivo direto (`Content-Disposition`
com nome datado, ex.: `pedidos_2026-06-01_2026-06-30.csv`).

## Colunas exportadas

**Pedidos** (uma linha por pedido): Número, Data do pedido, Status do pedido, Status do pagamento,
Status do frete, Cliente, E-mail, Cliente anonimizado, Subtotal, Desconto, Frete, Total, Método de
pagamento, Provider, ID externo do pagamento, Cupom, Qtde de itens, Cidade, Estado, Rastreio, Tem issue
operacional.

**Clientes:** Id, Nome, E-mail, Telefone, **Documento** (só Administrator), Removido, Anonimizado,
Marketing, Aceite de marketing, Aceite de termos, Aceite de política, Cadastrado em, Qtde de pedidos.

**Produtos:** Id, Nome, SKU, Categoria, Ativo, Removido, Preço, Preço promocional, Estoque, Reservado,
Disponível.

## RBAC

Permissões **dedicadas** (export tem risco maior que ver):

| Papel | ExportOrders | ExportCustomers | ExportProducts |
|---|---|---|---|
| Administrator | ✅ | ✅ | ✅ |
| Support | ✅ | ✅ | — |
| Finance | ✅ | — | — |
| Logistics | ✅ | — | ✅ |
| Auditor | — | — | — |

## LGPD / Segurança

- **Cliente anonimizado** → mascarado (nome "Cliente Anonimizado", sem e-mail/telefone/documento),
  inclusive na exportação de **pedidos** (join ao cliente atual; o snapshot histórico do pedido não
  reidentifica). Coluna "Cliente anonimizado? Sim/Não" reflete o estado atual.
- **Documento (CPF/CNPJ) só para Administrator** — outras roles com `ExportCustomers` não recebem a coluna.
- **Nunca** exporta dados de cartão (PAN/CVV/bandeira-token), tokens, secrets ou metadata técnica.
- Backend é a barreira: RBAC validado no servidor, sem bypass; cliente comum não acessa.
- Arquivo não é salvo em local público (resposta direta).

## Limites e performance

`AdminExports` (appsettings): `Enabled`, `MaxRowsOrders=10000`, `MaxRowsCustomers=10000`,
`MaxRowsProducts=20000`, `MaxOrderExportPeriodDays=366`, `CsvDelimiter=";"`, `IncludeUtf8Bom=true`.

- Projeção direta para DTO + `AsNoTracking`; lookups em lote (sem N+1).
- `Take(limite+1)` detecta excesso → **409 `export_limit_exceeded`** ("Refine os filtros e tente
  novamente.") antes de gerar o arquivo.
- Pedidos sem período → 400 ("Informe o período inicial e final para exportar pedidos."); período acima do
  máximo → 400.

## Auditoria

Toda exportação gera `AdminAuditLog` (`DataExported`): tipo, formato, filtros, nº de linhas,
`containedPersonalData`. **Não** registra as linhas exportadas.

## Formatos

- **CSV** — escritor próprio: UTF-8 com BOM (Excel pt-BR), delimitador `;`, escape RFC-4180
  (aspas/`;`/quebra de linha), datas `dd/MM/yyyy HH:mm`, decimais pt-BR, booleanos "Sim/Não".
- **XLSX** — ClosedXML (dependência gerenciada): cabeçalho em negrito, auto-filter, 1ª linha congelada,
  largura automática, tipos corretos (datas/números). Uma aba por recurso.

## Limitações da v1 (preparado para evoluir)

Exportação assíncrona (Worker), histórico/download posterior, agendamento/e-mail, importação, itens por
pedido (aba `Itens`), colunas inexistentes no domínio (slug/peso/dimensões/estoque mínimo, último login,
valor total comprado), mascaramento/permissão por coluna via UI. A arquitetura (`IAdminDataExportService`
+ writers + `ExportFormat`) já está pronta para a evolução assíncrona.
