# Object Storage (imagens e assets)

O backend abstrai object storage atrás de **`IFileStorageProvider`**
(`src/Store.Application/Abstractions/Services/IFileStorageProvider.cs`). O resto
da aplicação nunca fala com Cloudflare R2, AWS S3 ou Azure Blob diretamente.

Providers disponíveis (`src/Store.Infrastructure/Services/Storage/`):

| Provider        | Quando usar                | Implementação                          |
|-----------------|----------------------------|----------------------------------------|
| `Local`         | Desenvolvimento            | `LocalFileStorageProvider`             |
| `CloudflareR2`  | Produção (recomendado)     | `CloudflareR2StorageProvider` (S3 API) |
| `AzureBlob`     | Alternativo                | `AzureBlobFileStorageProvider`         |

`CloudflareR2StorageProvider` herda de `S3CompatibleFileStorageProvider`, que usa
o **AWS SDK S3**. Um futuro `S3StorageProvider` (AWS) só precisa fornecer
endpoint/credenciais — a lógica de Put/Delete já está na base.

As imagens são otimizadas no upload por `IImageProcessor`
(`ImageSharpImageProcessor`): o original é reencodado para **WebP** (máx. 1600px)
e um **thumbnail WebP** (400px) é gerado.

## Layout de storage keys

Geradas por `StorageKeys` (`src/Store.Application/Common/StorageKeys.cs`):

```
product-images/{productId}/{imageId}.webp
product-images/{productId}/{imageId}-thumb.webp
store-assets/logo.webp          (logo da loja)
store-assets/home-hero.webp     (banner principal da home)
email-assets/{templateKey}.webp (próxima fase)
```

### Assets visuais da loja (logo e banner da home)

Logo e banner da home são **geridos na tela de Identidade da Loja** (Admin →
Configurações → seção *Visual*), usando Cloudflare R2 via `IFileStorageProvider`
— o mesmo pipeline das imagens de produto (otimização WebP por `IImageProcessor`).

- Keys **fixas** (`store-assets/logo.webp` / `store-assets/home-hero.webp`): o
  upload substitui o arquivo anterior. Como a key não muda, a URL pública ganha
  **cache busting** `?v={UpdatedAt.Ticks}` a cada upload.
- A URL e a storage key ficam em `StoreSettings` (`LogoUrl`/`LogoStorageKey` e
  `HomeHeroImageUrl`/`HomeHeroStorageKey`).
- Endpoints (admin): `POST/DELETE /api/store-settings/logo` e
  `POST/DELETE /api/store-settings/home-hero` (multipart `file`; JPEG/PNG/WebP).
- Consumo: **storefront** lê via `GET /api/store-settings/public` (sem auth) —
  logo no header (fallback para o nome da loja) e banner na home (fallback para
  o gradiente). **E-mails** já consomem `LogoUrl` via o layout white-label.

## Variáveis de ambiente

> **Nunca commitar credenciais.** Os valores reais vêm de env vars / secrets.

```bash
# Provider: Local | CloudflareR2 | AzureBlob
Storage__Provider=CloudflareR2
Storage__MaxUploadSizeMb=5

# Cloudflare R2
Storage__R2__AccountId=
Storage__R2__AccessKeyId=
Storage__R2__SecretAccessKey=
Storage__R2__BucketName=
Storage__R2__PublicBaseUrl=

# Local (dev)
Storage__Provider=Local
Storage__LocalBasePath=./storage
Storage__PublicBaseUrl=http://localhost:5295/uploads
```

`.NET` mapeia `__` (dois underscores) para a hierarquia de seções
(`Storage:R2:AccountId`).

## Testar local (provider Local)

1. Em `appsettings.Development.json`, `Storage:Provider` já é `Local` e
   `PublicBaseUrl = http://localhost:5295/uploads`.
2. A API serve o diretório `LocalBasePath` em `/uploads` (configurado no
   `Program.cs`, apenas para o provider Local).
3. Suba a API (`dotnet run -p src/Store.Api`) e o admin
   (`npm run dev` em `frontend/admin-panel`).
4. Na tela de detalhe de um produto, seção **Imagens do produto**: arraste uma
   imagem, marque a principal, remova. As imagens aparecem no storefront
   (card, detalhe e carrinho).

> Se a API rodar em outra porta (ex.: `8080` no docker), ajuste
> `Storage__PublicBaseUrl` para a mesma origem, senão as URLs gravadas
> apontarão para a porta errada.

## Criar o bucket no Cloudflare R2

1. No painel da Cloudflare → **R2** → **Create bucket** (ex.: `store-prod`).
2. **R2 → Manage R2 API Tokens → Create API token** com permissão
   *Object Read & Write* no bucket. Guarde `Access Key ID` e `Secret Access Key`.
3. O **Account ID** está no painel do R2 (usado no endpoint
   `https://{AccountId}.r2.cloudflarestorage.com`).
4. **Acesso público às imagens** (escolha um):
   - **r2.dev** (rápido p/ testes): habilite *Public Development URL* no bucket;
     `PublicBaseUrl = https://pub-xxxxxxxx.r2.dev`.
   - **Domínio custom** (produção): conecte um domínio (ex.: `cdn.minhaloja.com`)
     ao bucket; `PublicBaseUrl = https://cdn.minhaloja.com`.

## Testar com R2 real

```bash
export Storage__Provider=CloudflareR2
export Storage__R2__AccountId=...      # do painel R2
export Storage__R2__AccessKeyId=...    # do API token
export Storage__R2__SecretAccessKey=...
export Storage__R2__BucketName=store-prod
export Storage__R2__PublicBaseUrl=https://pub-xxxxxxxx.r2.dev
dotnet run --project src/Store.Api
```

Faça upload de uma imagem pelo admin: o backend processa para WebP, envia
`{imageId}.webp` e `{imageId}-thumb.webp` ao bucket e devolve a URL pública
(`PublicBaseUrl/{key}`). Confirme abrindo a URL no navegador.

## Trocar de provider no futuro

1. Ajuste `Storage:Provider` (e as credenciais correspondentes).
2. Nenhuma mudança de código é necessária para Local/CloudflareR2/AzureBlob.
3. Para um novo provider S3-compatível (AWS S3, MinIO): crie uma subclasse de
   `S3CompatibleFileStorageProvider`, registre-a em
   `DependencyInjection.RegisterFileStorage` e adicione o branch no enum
   `StorageProvider`.

## Segurança

- `AccessKeyId`/`SecretAccessKey` **nunca** chegam ao frontend.
- Todo upload passa pelo backend (`POST /api/products/{id}/images`, `AdminOnly`).
- O cliente final só consome **URLs públicas**; nunca fala direto com o R2.
