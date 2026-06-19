# Deploy na Azure — Guia técnico (Fase 7)

Este documento descreve como configurar a API para rodar em Azure (App Service for Linux Container ou Azure Container Apps) sem alterar código. **Não cria infraestrutura real.** Apenas mapeia o que precisa estar configurado.

---

## 1. Imagem de container

O `Dockerfile` produz uma imagem `dotnet/aspnet:8.0` que expõe **8080** e lê `ASPNETCORE_URLS=http://+:8080`.

- **Azure Container Apps:** funciona out-of-the-box (target port = 8080).
- **Azure App Service for Linux Container:** definir `WEBSITES_PORT=8080` nas configurações da aplicação para que o front-end do App Service encaminhe para a porta certa.

Build/push (referência, **não executar**):

```bash
az acr build -r <registry> -t store-api:<tag> .
# ou docker build/push manual
docker build -t <registry>.azurecr.io/store-api:<tag> .
docker push <registry>.azurecr.io/store-api:<tag>
```

---

## 2. Variáveis de ambiente

Toda configuração sensível vem de env vars. **Nenhum valor real é commitado.** Veja `.env.example` para um modelo.

| Variável | Obrigatória? | Origem sugerida | Exemplo |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | sim | App Service / Container Apps | `Production` |
| `ASPNETCORE_URLS` | sim | App Service / Container Apps | `http://+:8080` |
| `WEBSITES_PORT` | App Service container | App Service config | `8080` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | recomendado | App config | `true` |
| `ConnectionStrings__DefaultConnection` | sim | Key Vault | `Host=<server>.postgres.database.azure.com;Database=store;Username=<user>;Password=<pwd>;SslMode=Require;Trust Server Certificate=true` |
| `Jwt__Key` | sim | Key Vault | base64 ≥ 32 bytes |
| `Jwt__Issuer` | sim | App config | `Store.Api` |
| `Jwt__Audience` | sim | App config | `Store.Clients` |
| `Jwt__ExpirationMinutes` | opcional | App config | `60` |
| `Cors__AllowedOrigins__0` | sim em prod | App config | `https://meu-front.exemplo.com` |
| `Storage__Provider` | sim | App config | `AzureBlob` |
| `Storage__AzureConnectionString` | sim em prod | Key Vault | `DefaultEndpointsProtocol=https;AccountName=...;AccountKey=...;EndpointSuffix=core.windows.net` |
| `Storage__AzureContainer` | opcional | App config | `uploads` |
| `Storage__PublicBaseUrl` | opcional | App config | `https://<account>.blob.core.windows.net/uploads` |
| `ApplicationInsights__ConnectionString` ou `APPLICATIONINSIGHTS_CONNECTION_STRING` | opcional | App Insights | `InstrumentationKey=...;IngestionEndpoint=...` |
| `Shipping__BaseCost`, `Shipping__PerItemCost`, `Shipping__FreeAboveQuantity`, `Shipping__EstimatedDays` | opcional | App config | já têm defaults |
| `PaymentGateway__Mode` | opcional | App config | `AlwaysApprove` / `AlwaysRefuse` / `Random` |
| `ViaCep__BaseUrl`, `ViaCep__TimeoutSeconds` | opcional | App config | já têm defaults |

> **Notação:** no Azure App Service / Container Apps, configure `Storage:AzureConnectionString` como **`Storage__AzureConnectionString`** (dois underscores). O .NET resolve para a mesma seção JSON.

---

## 3. Azure Database for PostgreSQL

A connection string vem inteiramente de `ConnectionStrings__DefaultConnection`. **Não há fallback.**

Pontos de atenção:

- **SSL obrigatório:** Azure Postgres exige TLS. Use `SslMode=Require`. Em casos com certificado intermediário ainda não confiável pelo runtime, `Trust Server Certificate=true` é aceitável temporariamente.
- **Firewall:** liberar IP do App Service / sub-rede do Container Apps.
- **Migrations:** **não rodam automaticamente** no startup (risco em scale-out). Aplique fora do processo:

```bash
# Pipeline / job manual com conexão pronta:
dotnet ef database update \
  -p src/Store.Infrastructure \
  -s src/Store.Api \
  --connection "Host=<server>.postgres.database.azure.com;Database=store;Username=<user>;Password=<pwd>;SslMode=Require"
```

- **HealthCheck `postgres`** já está ligado em `/health/ready`.

---

## 4. Object Storage

O provider de storage é escolhido por `Storage:Provider` (ver guia completo em [STORAGE.md](STORAGE.md)):

- `Local` (default em dev): grava em `Storage:LocalBasePath` e serve em `/uploads`.
- `CloudflareR2` (**default de produção** desde a ADR-023): API compatível com S3, via AWS SDK.
- `AzureBlob`: usa `Azure.Storage.Blobs` com a connection string em `Storage:AzureConnectionString`.

Em `appsettings.Production.json`, `Provider` está como `CloudflareR2`; as credenciais (`Storage:R2:*`) vêm de env var (vazias no JSON). Azure Blob continua suportado caso o deploy seja todo em Azure.

### Testar Azure Blob localmente (Azurite)

O `docker-compose.yml` traz um serviço opcional sob o profile `azurite`:

```bash
docker compose --profile azurite up -d
```

Exporta as portas 10000-10002. Connection string típica:

```
DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEEHttiwgvjGTOiPNu2hp7n4G0VgM3qO1n0jZ2t5dRKBuFFuxJ7TILSp1MqgFmA==;BlobEndpoint=http://localhost:10000/devstoreaccount1;
```

### HealthCheck

Quando `Storage:Provider=AzureBlob` **e** a connection string está preenchida, o endpoint `/health/ready` inclui o check `azure-blob`. Em dev com provider `Local`, só o check `storage-local` (`LocalStorageHealthCheck`) é registrado.

---

## 5. Application Insights

Telemetria é **opt-in**: só liga quando `ApplicationInsights:ConnectionString` ou `APPLICATIONINSIGHTS_CONNECTION_STRING` estiver definida.

- Em dev sem env var: nada é registrado, nada é enviado.
- Em prod com env var: `AddApplicationInsightsTelemetry` é chamado e captura requests, dependencies, exceptions automaticamente.

CorrelationId é propagado pelo middleware `CorrelationIdMiddleware`:

- Lê `X-Correlation-Id` do request ou gera um GUID (32 chars).
- Adiciona à resposta no mesmo header.
- Enriquece o Serilog (`{CorrelationId}` aparece nos logs estruturados).

---

## 6. Azure Key Vault (não obrigatório localmente)

Em prod, sugerimos guardar secrets (`Jwt__Key`, `ConnectionStrings__DefaultConnection`, `Storage__AzureConnectionString`, `ApplicationInsights__ConnectionString`) no Key Vault e referenciá-los como Managed Identity references no App Service / Container Apps.

Para o app ler do Key Vault diretamente no boot (alternativa), adicionar pacotes e 3 linhas em `Program.cs` quando for hora de fazer deploy:

```csharp
// Adicionar ao .csproj:
//   <PackageReference Include="Azure.Identity" Version="1.13.1" />
//   <PackageReference Include="Azure.Extensions.AspNetCore.Configuration.Secrets" Version="1.3.2" />

var kvUri = builder.Configuration["KeyVault:Uri"];
if (!string.IsNullOrWhiteSpace(kvUri))
{
    builder.Configuration.AddAzureKeyVault(
        new Uri(kvUri),
        new DefaultAzureCredential());
}
```

Não está adicionado agora por não haver deploy nesta fase. Documentado para Fase 8/deploy.

---

## 7. ForwardedHeaders (proxy)

App Service / Container Apps terminam TLS no proxy e encaminham HTTP. Sem `ForwardedHeaders`, a API não enxerga `https` no `Request.Scheme` e gera URLs incorretas em redirecionamentos.

Ligado por:

- `ForwardedHeaders:Enabled=true` em `appsettings.Production.json` (default).
- ou env var `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.

Em dev local, fica desligado para não interferir.

---

## 8. Health checks

| Endpoint | Predicado | Conteúdo |
|---|---|---|
| `/health` | qualquer | todos os checks |
| `/health/ready` | tag `ready` | `postgres` + `storage-local` ou `azure-blob` |
| `/health/live` | nenhum | apenas confirma que o host responde |

**Probes sugeridas no Azure:**

| Plataforma | Liveness | Readiness | Startup |
|---|---|---|---|
| App Service | `/health/live` | `/health/ready` | — |
| Container Apps | `/health/live` | `/health/ready` | `/health/live` |

---

## 9. CORS

`Cors:AllowedOrigins` é um array. Default em produção: **vazio = nenhuma origem aceita** (failure-safe).

Para liberar uma origem específica via env vars:

```
Cors__AllowedOrigins__0=https://meu-front.exemplo.com
Cors__AllowedOrigins__1=https://admin.exemplo.com
```

---

## 10. Roadmap pós-Fase 7 (intencionalmente fora)

Os itens abaixo estavam no checklist da Fase 7 do plano original, mas foram **deferidos** porque a aplicação ainda não tem consumidores reais para eles. Adicioná-los agora seria overengineering (CLAUDE.md: "Evitar abstrações inúteis").

### Azure Service Bus

Eventos candidatos quando houver consumidor real:

- `OrderCreated`
- `PaymentApproved`
- `OrderCanceled`
- `ProductStockChanged`

Trabalho previsto:
- `IIntegrationEventPublisher` na Application.
- Implementação `AzureServiceBusEventPublisher` em Infrastructure.
- Outbox pattern para garantia transacional (se o evento for crítico).
- Acoplamento zero do Domain ao Service Bus (Domain só dispara DomainEvent; Application mapeia para IntegrationEvent).

### Azure Cache for Redis

Hot paths candidatos:
- Catálogo de produtos (listagem/busca por slug).
- Categorias.
- Sessões/carrinho, **se** a decisão arquitetural justificar (hoje o carrinho persiste em Postgres).

Trabalho previsto:
- Abstração `ICacheService` em Application.
- Decorator de repositório em Infrastructure.
- Configuração via `Cache:Provider` (`InMemory` / `Redis`).

### Outros itens não implementados

- IaC (Bicep/Terraform).
- Pipeline de CI/CD (GitHub Actions / Azure DevOps).
- Container registry (ACR).
- Front Door / API Management.

Tudo isso entra na esteira de deploy real (fora do escopo desta fase).

---

## 11. Checklist final de deploy (referência)

Antes do primeiro deploy de verdade:

- [ ] Criar Resource Group, App Service Plan (Linux) ou Container Apps Environment.
- [ ] Provisionar Azure Database for PostgreSQL Flexible Server, firewall e DB `store`.
- [ ] Provisionar Storage Account + container `uploads`.
- [ ] Provisionar Application Insights (opcional).
- [ ] Provisionar Key Vault e mover secrets pra lá.
- [ ] Configurar App settings com todas as env vars da seção 2.
- [ ] Aplicar migrations via job/pipeline antes do primeiro start.
- [ ] Configurar probes de liveness/readiness apontando para `/health/live` e `/health/ready`.
- [ ] Configurar CORS com origens reais.
- [ ] Validar `/swagger` desligado em produção (já está — Swagger UI só sobe em `IsDevelopment()`).
