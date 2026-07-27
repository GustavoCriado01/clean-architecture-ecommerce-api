# QA — Plano de Testes Manuais

> Checklist de validação **manual** (feito por uma pessoa, no navegador) a ser
> executado a cada entrega relevante, antes de liberar uma nova feature.
> Não substitui os testes automatizados — complementa.

## Como usar

1. Suba o ambiente local:
   - Backend (API): `http://localhost:8080` (`dotnet run` em `src/Store.Api`, perfil/URL 8080).
   - Storefront: `http://localhost:3000`
   - Admin: `http://localhost:5173`
   - Postgres via container `store-postgres`.
   - Storage: Cloudflare R2 (provider `CloudflareR2`).
2. Para cada item, marque `[x]` quando passar e registre no fim qualquer
   comportamento divergente.
3. Bugs encontrados vão para `docs/KNOWN-ISSUES.md`.

### Credenciais de teste
- Admin: `admin@store.local` / `admin123`
- Token rápido de dev (Swagger `POST /api/auth/dev-token`): role `Admin` ou `Customer`.
- Confirmação de e-mail em dev sem caixa real: `POST /api/auth/dev-confirm-email` `{ "email": "..." }`.

---

## B.1 PRODUTOS

- [ ] Criar produto
- [ ] Editar produto
- [ ] Ativar produto
- [ ] Desativar produto
- [ ] Alterar SKU
- [ ] Categoria obrigatória (não deixa salvar sem categoria)
- [ ] Produto sem imagem (mostra placeholder, não quebra layout)
- [ ] Produto com 1 imagem
- [ ] Produto com múltiplas imagens
- [ ] Alterar imagem principal
- [ ] Remover imagem
- [ ] Produto continua renderizando após refresh

**Atenção (regressão de imagem):** após upload a imagem deve aparecer no Admin
**e** na Storefront, **e continuar aparecendo após refresh e após reiniciar a aplicação**.

---

## B.2 CATEGORIAS

- [ ] Criar categoria
- [ ] Editar categoria
- [ ] Ativar categoria
- [ ] Desativar categoria

**Regras:**
- [ ] Desativar categoria desativa os produtos dela
- [ ] Ativar categoria reativa os produtos dela

---

## B.3 CLIENTES

- [ ] Cadastro
- [ ] Login
- [ ] Logout
- [ ] Confirmação de e-mail
- [ ] Reenvio de código
- [ ] Alteração de perfil
- [ ] Alteração de senha
- [ ] Reset de senha
- [ ] Cliente com >30 dias sem confirmação fica bloqueado

---

## B.4 ENDEREÇOS

- [ ] Criar endereço
- [ ] Editar endereço
- [ ] Excluir endereço
- [ ] Definir principal
- [ ] Exclusão do endereço principal (comportamento correto ao remover o principal)

---

## B.5 CARRINHO

- [ ] Adicionar produto
- [ ] Remover produto
- [ ] Alterar quantidade
- [ ] Limite de estoque (não permite acima do disponível)
- [ ] Persistência após refresh

---

## B.6 CUPONS

- [ ] Cupom fixo
- [ ] Cupom percentual
- [ ] Cupom inválido (rejeitado)
- [ ] Cupom expirado (rejeitado)
- [ ] Cupom desativado (rejeitado)
- [ ] Valor do desconto calculado corretamente

**Atenção (bug já corrigido):** o **desconto exibido** na tela deve ser **igual**
ao **desconto realmente aplicado** no total.

---

## B.7 CHECKOUT

- [ ] Cliente anônimo
- [ ] Cliente autenticado
- [ ] Fluxo em 2 passos
- [ ] CEP (busca/validação)
- [ ] Frete calculado
- [ ] Cupom aplicado
- [ ] Resumo final coerente
- [ ] Total final correto

**Fórmula a conferir:**
```
Total final = Total dos produtos + Frete − Cupom
```

---

## B.8 PAGAMENTOS

- [ ] Pagamento pendente
- [ ] Pagamento aprovado
- [ ] Pagamento recusado
- [ ] Reembolso

**Regras:**
- [ ] Pedido não vai para "preparando" sem pagamento aprovado
- [ ] Pedido não muda de status indevidamente

---

## B.9 PEDIDOS

- [ ] Criar pedido
- [ ] Aprovar pagamento
- [ ] Preparar
- [ ] Enviar
- [ ] Entregar

---

## B.10 CANCELAMENTO

**Cliente:**
- [ ] Cancelar pedido
- [ ] Modal de confirmação aparece
- [ ] Pedido fica como cancelado
- [ ] Pagamento é reembolsado

**Admin:**
- [ ] Cancelar pedido
- [ ] Modal de confirmação aparece
- [ ] Pedido fica como cancelado
- [ ] Pagamento é reembolsado

---

## B.11 REEMBOLSO

**Admin:**
- [ ] Reembolsar pagamento

**Conferir:**
- [ ] Pedido → `Cancelado`
- [ ] Pagamento → `Reembolsado`

**NUNCA:** o **Pedido** ficar com status `Reembolsado`
(reembolso é estado do **pagamento**, não do pedido — regra já corrigida).

---

## B.12 EMAILS

- [ ] Confirmação de cadastro
- [ ] Reenvio de código
- [ ] Reset de senha
- [ ] Pedido criado
- [ ] Pagamento aprovado
- [ ] Pedido preparando
- [ ] Pedido enviado
- [ ] Pedido entregue
- [ ] Pedido cancelado
- [ ] Admin — venda realizada
- [ ] Admin — reembolso

---

## B.13 HANGFIRE (jobs)

- [ ] Job de estoque baixo dispara
- [ ] Job de resumo comercial dispara
- [ ] E-mail é recebido
- [ ] Template correto

---

## B.14 CLOUDFLARE R2 (storage)

- [ ] Upload
- [ ] Renderização (Admin **e** Storefront)
- [ ] Troca de imagem principal
- [ ] Exclusão
- [ ] Persistência (após refresh e após reiniciar a aplicação)
- [ ] URL pública responde 200 e abre no navegador

---

## Registro da execução

| Data | Versão/commit | Quem testou | Resultado | Observações |
|------|---------------|-------------|-----------|-------------|
|      |               |             |           |             |
