#!/usr/bin/env python3
"""
Seed de dados de DEMONSTRAÇÃO para desenvolvimento (loja + pedidos).

Popula a API com um catálogo (categorias + produtos com promoções), alguns
clientes e pedidos pagos em status variados — o suficiente para o Dashboard do
admin exibir indicadores (receita, pedidos por status, top produtos) e para a
vitrine ter conteúdo.

Uso APENAS em ambiente de Development (usa endpoints /api/auth/dev-confirm-email
e o gateway de pagamento fake em modo AlwaysApprove). NÃO usar em produção.

Pré-requisitos:
  - Backend rodando (Development). Ex.: docker compose up -d  (API em :8080)
    ou `dotnet run` (:5295). Ajuste BASE_URL abaixo conforme a porta.
  - Migrations aplicadas (dotnet ef database update).
  - Admin seedado (padrão: admin@store.local / admin123).

Execução:
  python scripts/seed_demo.py
  BASE_URL=http://localhost:5295 python scripts/seed_demo.py   # porta alternativa

Idempotente no catálogo (pula categorias/produtos já existentes por slug/SKU).
Cada execução adiciona novos clientes/pedidos (os e-mails de demo são reaproveitados).

Observação: imagens de produto NÃO são semeadas aqui — na aplicação real elas são
enviadas pelo admin e servidas via Cloudflare R2 (fora do escopo deste seed de API).

Sem dependências externas — usa apenas a biblioteca padrão do Python 3.
"""
import json
import os
import random
import sys
import urllib.error
import urllib.request

# Garante saída UTF-8 no console (Windows usa cp1252 por padrão e quebraria nos acentos).
try:
    sys.stdout.reconfigure(encoding="utf-8")
except Exception:
    pass

BASE_URL = os.environ.get("BASE_URL", "http://localhost:8080").rstrip("/")
ADMIN_EMAIL = os.environ.get("ADMIN_EMAIL", "admin@store.local")
ADMIN_PASSWORD = os.environ.get("ADMIN_PASSWORD", "admin123")
CUSTOMER_PASSWORD = "Senha@123"  # atende à política de senha forte

random.seed(42)  # dados de demo reproduzíveis


def api(method, path, token=None, body=None, idem=None):
    data = json.dumps(body).encode("utf-8") if body is not None else None
    req = urllib.request.Request(BASE_URL + path, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", "Bearer " + token)
    if idem:
        req.add_header("Idempotency-Key", idem)
    try:
        with urllib.request.urlopen(req) as resp:
            raw = resp.read().decode("utf-8")
            return resp.status, (json.loads(raw) if raw else None)
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode("utf-8", "replace")


def must(cond, msg):
    if not cond:
        raise SystemExit("ERRO: " + msg)


# ---- Dados de demonstração ------------------------------------------------

CATEGORIES = [
    ("Eletrônicos", "eletronicos"),
    ("Moda", "moda"),
    ("Casa & Decoração", "casa-decoracao"),
    ("Livros", "livros"),
]

# (nome, sku, preço, estoque, descrição, categoria, promo|None)
PRODUCTS = [
    ("Fone Bluetooth com Cancelamento de Ruído", "FONE-ANC-01", 349.90, 45, "Fone over-ear com ANC híbrido, 40h de bateria e conexão multiponto.", "Eletrônicos", 279.90),
    ("Smartwatch Fit GPS", "SMWT-FIT-02", 599.00, 30, "Monitor de frequência cardíaca, GPS integrado e 14 dias de autonomia.", "Eletrônicos", None),
    ("Teclado Mecânico RGB", "TECL-MEC-03", 429.90, 22, "Switches hot-swap, ABNT2, iluminação RGB por tecla e corpo de alumínio.", "Eletrônicos", 379.90),
    ("Mouse Gamer 16000 DPI", "MOUS-GMR-04", 189.90, 60, "Sensor óptico de 16000 DPI, 6 botões programáveis e peso ajustável.", "Eletrônicos", None),
    ("Tênis Runner Leve", "TENIS-RUN-05", 299.90, 40, "Amortecimento responsivo, cabedal em mesh respirável, ideal para corrida.", "Moda", 249.90),
    ("Jaqueta Corta-Vento", "JAQ-CV-06", 259.90, 18, "Tecido impermeável e leve, com capuz ajustável e bolsos com zíper.", "Moda", None),
    ("Mochila Urbana 25L", "MOCH-URB-07", 199.90, 33, "Compartimento para notebook 15\", material resistente à água.", "Moda", None),
    ("Luminária de Mesa LED", "LUM-LED-08", 149.90, 27, "3 temperaturas de cor, brilho ajustável e porta USB de carregamento.", "Casa & Decoração", None),
    ("Cafeteira Espresso", "CAF-ESP-09", 899.00, 12, "15 bar de pressão, vaporizador para cappuccino e reservatório de 1,5L.", "Casa & Decoração", 799.00),
    ("Conjunto de Panelas 5 peças", "PAN-CJ-10", 459.90, 20, "Antiaderente de alta durabilidade, cabos anatômicos e fundo triplo.", "Casa & Decoração", None),
    ("Clean Architecture (livro)", "LIV-CA-11", 89.90, 100, "Guia definitivo de arquitetura de software por Robert C. Martin.", "Livros", None),
    ("O Programador Pragmático", "LIV-PP-12", 99.90, 80, "Clássico sobre boas práticas e ofício de programar.", "Livros", 84.90),
]

CUSTOMERS = [
    ("Ana Souza", "ana.souza@demo.local"),
    ("Bruno Lima", "bruno.lima@demo.local"),
    ("Carla Mendes", "carla.mendes@demo.local"),
    ("Diego Rocha", "diego.rocha@demo.local"),
    ("Elaine Costa", "elaine.costa@demo.local"),
    ("Felipe Alves", "felipe.alves@demo.local"),
    ("Gabriela Nunes", "gabriela.nunes@demo.local"),
    ("Henrique Dias", "henrique.dias@demo.local"),
    ("Isabela Pinto", "isabela.pinto@demo.local"),
    ("João Ferreira", "joao.ferreira@demo.local"),
]

ADDRESS = {
    "street": "Av. Paulista", "number": "1000", "complement": "Conj. 101",
    "neighborhood": "Bela Vista", "city": "São Paulo", "state": "SP",
    "zipCode": "01310100", "country": "Brasil", "isPrimary": True,
}

# Sequências de transição de status (via admin) para dar variedade ao dashboard.
STATUS_FLOWS = [
    [],                                        # fica Paid
    ["Preparing"],
    ["Preparing", "Shipped"],
    ["Preparing", "Shipped", "Delivered"],
]


def main():
    print(f"Seed de demonstração → {BASE_URL}")

    # 1) Login admin
    st, resp = api("POST", "/api/admin/auth/login", body={"email": ADMIN_EMAIL, "password": ADMIN_PASSWORD})
    must(st == 200 and isinstance(resp, dict) and resp.get("token"), f"login admin falhou ({st}): {resp}")
    admin = resp["token"]
    print("• admin autenticado")

    # 2) Categorias (idempotente por slug)
    st, existing = api("GET", "/api/categories", admin)
    have = {c["slug"]: c["id"] for c in (existing.get("data") if isinstance(existing, dict) else existing) or []} if st == 200 else {}
    cat_id = {}
    for name, slug in CATEGORIES:
        if slug in have:
            cat_id[name] = have[slug]
            continue
        st, r = api("POST", "/api/categories", admin, {"name": name, "slug": slug})
        must(st in (200, 201), f"categoria {name} ({st}): {r}")
        cat_id[name] = r["id"]
    print(f"• {len(cat_id)} categorias")

    # 3) Produtos (idempotente por SKU)
    st, plist = api("GET", "/api/products?page=1&pageSize=200", admin)
    have_sku = {p["sku"]: p["id"] for p in (plist.get("data") if isinstance(plist, dict) else []) or []} if st == 200 else {}
    prod_id = {}
    for name, sku, price, stock, desc, cat, promo in PRODUCTS:
        if sku in have_sku:
            prod_id[sku] = have_sku[sku]
            continue
        body = {"name": name, "description": desc, "sku": sku, "price": price,
                "currency": "BRL", "stock": stock, "categoryId": cat_id[cat]}
        st, r = api("POST", "/api/products", admin, body)
        must(st in (200, 201), f"produto {sku} ({st}): {r}")
        pid = r["id"]
        if promo is not None:
            api("PUT", f"/api/products/{pid}", admin, {
                "name": name, "description": desc, "sku": sku, "price": price,
                "currency": "BRL", "promotionalPrice": promo, "categoryId": cat_id[cat]})
        prod_id[sku] = pid
    print(f"• {len(prod_id)} produtos")

    all_skus = list(prod_id.keys())
    orders_made = 0

    # 4) Clientes + pedidos pagos
    for idx, (name, email) in enumerate(CUSTOMERS):
        api("POST", "/api/auth/register", body={
            "name": name, "email": email, "phone": None, "password": CUSTOMER_PASSWORD,
            "confirmPassword": CUSTOMER_PASSWORD, "acceptedTerms": True, "acceptsMarketing": bool(idx % 2)})
        # confirma o e-mail (dev) e obtém o token do cliente
        st, sess = api("POST", "/api/auth/dev-confirm-email", body={"email": email})
        must(st == 200 and isinstance(sess, dict) and sess.get("token"), f"dev-confirm-email {email} ({st}): {sess}")
        tok, customer_id = sess["token"], sess["userId"]

        st, addr = api("POST", f"/api/customers/{customer_id}/addresses", tok, ADDRESS)
        must(st in (200, 201) and isinstance(addr, dict), f"endereço {email} ({st}): {addr}")
        address_id = addr.get("addressId") or addr.get("id")

        # 1 pedido por cliente (carrinho novo → evita reuso/idempotência colapsar).
        st, cart = api("POST", "/api/carts", tok)
        must(st in (200, 201), f"carrinho {email} ({st}): {cart}")
        cart_id = cart["id"]
        for sku in random.sample(all_skus, random.randint(1, 3)):
            api("POST", f"/api/carts/{cart_id}/items", tok, {"productId": prod_id[sku], "quantity": random.randint(1, 2)})

        key = f"seed-{customer_id}-{cart_id}"
        st, order = api("POST", "/api/orders", tok, {"cartId": cart_id, "shippingAddressId": address_id}, idem=key)
        if st not in (200, 201):
            print(f"  ! pedido de {email} pulado ({st}): {order}")
            continue
        order_id = order["id"]

        # Pagamento: cria e APROVA (endpoint de dev simulate-approval, admin) → pedido Pago.
        st, pay = api("POST", "/api/payments", tok, {"orderId": order_id, "method": "Pix"}, idem="pay-" + key)
        if st in (200, 201) and isinstance(pay, dict):
            api("POST", f"/api/payments/{pay['id']}/simulate-approval", admin)
        orders_made += 1

        # Avança o status (via admin) para variar o dashboard (pagamento já aprovado).
        for status in random.choice(STATUS_FLOWS):
            s, _ = api("PATCH", f"/api/orders/{order_id}/status", admin, {"newStatus": status})
            if s not in (200, 204):
                break

    print(f"• {len(CUSTOMERS)} clientes, {orders_made} pedidos pagos")
    print("Seed concluído.")


if __name__ == "__main__":
    main()
