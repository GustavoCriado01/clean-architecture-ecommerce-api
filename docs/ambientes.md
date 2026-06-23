# Ambientes

Documento de referência dos ambientes da loja virtual. Hoje só **DEV** está montado; **HML** e **PRD** ficam reservados para quando houver hospedagem definida.

| Ambiente | Status | Hospedagem | Acesso externo |
|----------|--------|------------|----------------|
| **DEV**  | ✅ Ativo | Máquina local do dev | Cloudflare quick tunnel |
| **HML**  | ⬜ A definir | — | — |
| **PRD**  | ⬜ A definir | — | — |

---

## DEV (desenvolvimento / testes)

Roda **100% na máquina local** do desenvolvedor e é exposto para outros computadores (PC da empresa, casa etc.) via **Cloudflare quick tunnel** — sem instalar nada no computador remoto (basta um navegador).

### Componentes

| Componente | Porta local | Observação |
|------------|-------------|------------|
| Postgres | 5432 | Container Docker `store-pg` (db/user/pass = `store`) |
| Store.Api | 8080 | API REST + Swagger em `/swagger` |
| Store.Worker | 8081 | Hangfire — processa filas (e-mails, jobs). **Obrigatório** para e-mails saírem |
| Storefront (Vite) | 3000 | Loja; proxy `/api` → API local |
| Admin panel (Vite) | 5173 | Painel administrativo; proxy `/api` → API local |

> O backend fica neste repositório; o frontend está em repositório separado
> (`/home/gcriado/Downloads/ecommerce-frontend`, apps em `frontend/storefront` e `frontend/admin-panel`).

### Acesso externo (Cloudflare quick tunnel)

Cada frontend ganha um túnel próprio com URL pública `https://<aleatório>.trycloudflare.com`.
A API **não** é exposta diretamente: cada frontend Vite faz proxy de `/api` para a API local
(`server.proxy` no `vite.config.ts` + `VITE_API_BASE_URL` vazio). Vantagens:

- **Sem CORS** (frontend e API ficam na mesma origem do ponto de vista do navegador).
- **Sem túnel separado para a API.**
- `allowedHosts: ['.trycloudflare.com']` no Vite aceita qualquer URL futura → no restart do túnel **não é preciso reconfigurar nada**, só compartilhar o link novo.

⚠️ **As URLs `*.trycloudflare.com` mudam a cada vez que o túnel sobe.** As URLs atuais são
impressas pelo `dev-up.sh` e também gravadas em `.devrun/urls.txt`.

⚠️ **O túnel é público:** quem tiver o link acessa. É aceitável para testes pessoais, mas
**não** é um ambiente seguro/produtivo. Se for deixar exposto por muito tempo, troque a senha
padrão do admin.

> Para URLs **fixas** (sem trocar a cada restart) seria necessário um *named tunnel* do
> Cloudflare, que exige um domínio. Fora do escopo atual.

### Como subir / derrubar

```bash
# subir tudo (Postgres + API + Worker + frontends + túneis) e imprimir as URLs públicas
scripts/dev-up.sh

# derrubar (mantém o Postgres no ar)
scripts/dev-down.sh

# derrubar incluindo o Postgres
scripts/dev-down.sh --pg
```

> Atalho: basta pedir ao Claude Code **"sobe a solução pra mim"** que ele executa o
> `dev-up.sh` e devolve as URLs públicas atuais.

Logs e PIDs de cada processo ficam em `.devrun/` (ignorado pelo git):
`api.log`, `worker.log`, `storefront.log`, `admin.log`, `tunnel-storefront.log`,
`tunnel-admin.log`, `urls.txt`.

### Credenciais / dados

- Admin seed: `admin@store.local` / `admin123`.
- O banco de DEV pode estar com catálogo vazio (apenas o admin). Popular conforme a necessidade dos testes.

### Pré-requisitos da máquina (já configurados)

- **.NET 8** em user space (`DOTNET_ROOT=$HOME/.local/dotnet`).
- **Node** via `nvm`.
- **Docker** (container `store-pg`).
- **cloudflared** em `~/.local/bin/cloudflared`.

---

## HML (homologação)

⬜ **Não provisionado.** Reservado para validação pré-produção quando houver hospedagem
(ex.: Azure). A definir: infraestrutura, banco gerenciado, domínio, pipeline de deploy,
variáveis de ambiente/secrets.

## PRD (produção)

⬜ **Não provisionado.** Reservado para o ambiente produtivo. A definir: infraestrutura,
alta disponibilidade, banco gerenciado, domínio + TLS, segredos, observabilidade,
backup/ret, e endurecimento de segurança (ex.: remover credenciais padrão, rate limiting,
HTTPS obrigatório).
