# Fase 7 — Cloud e Azure

## Objetivo

Preparar o backend para rodar em cloud, preferencialmente Azure.

Não precisa criar infraestrutura real na Azure nesta fase, mas o código e a configuração devem estar preparados.

> Status: **CONCLUÍDA (2026-05-12)** — App Service/Container Apps, Postgres SSL documentado, Blob Storage com Azurite opcional, Application Insights opt-in, ForwardedHeaders condicional, CorrelationId middleware, health checks cloud-friendly. Service Bus e Redis intencionalmente adiados. Build verde, 244 unit + 66 integration verdes. Documentação em `docs/cloud-azure.md`.

## Azure App Service ou Azure Container Apps

- [x] Garantir que API rode em container (`Dockerfile` ASPNET 8 + `EXPOSE 8080`).
- [x] Expor porta corretamente (porta 8080 padrão; `WEBSITES_PORT=8080` documentado para App Service).
- [x] Usar variáveis de ambiente (Jwt, Cors, ConnectionStrings, Storage — todas via env vars).
- [x] Não depender de configuração local (`appsettings.Production.json` mantém defaults seguros; valores sensíveis vazios).
- [x] Configurar health checks para ambiente cloud (`/health`, `/health/ready`, `/health/live`).

## Azure Database for PostgreSQL

- [x] Connection string por variável de ambiente (`ConnectionStrings__DefaultConnection`).
- [x] Não hardcodar usuário/senha (sem fallback no código; sem valor em `appsettings.Production.json`).
- [x] Documentar configuração (`docs/cloud-azure.md` seção 3, com `SslMode=Require` e exemplo).
- [x] Garantir migrations aplicáveis em ambiente externo (comando `dotnet ef database update --connection ...` documentado; **não** roda no startup para evitar race em scale-out).

## Azure Blob Storage

- [x] StorageSettings por configuração (`Storage:Provider`, `Storage:AzureConnectionString`, `Storage:AzureContainer`, `Storage:PublicBaseUrl`).
- [x] `AzureBlobFileStorageService` implementado (já estava da Fase 4; revalidado).
- [x] Container configurável (`Storage:AzureContainer`).
- [x] Upload de imagem de produto (endpoint `POST /api/products/{id}/images` — Fase 5; usa `IFileStorageService` injetado).
- [x] Delete de imagem (`IFileStorageService.DeleteAsync` — Fase 4).
- [x] Validação de arquivo (já existe no `UploadProductImageCommand` da Application).
- [x] Azurite local opcional (`docker compose --profile azurite up`).
- [x] Health check `azure-blob` registrado quando `Storage:Provider=AzureBlob` **e** connection string preenchida.

## Azure Key Vault

- [x] Preparar estrutura para secrets (env vars padronizadas; mapeamento em `docs/cloud-azure.md`).
- [x] Documentar uso futuro (snippet de 3 linhas em `docs/cloud-azure.md` seção 6 — `AddAzureKeyVault` + `DefaultAzureCredential`).
- [x] Não obrigar Key Vault no ambiente local (nenhum pacote `Azure.Identity` adicionado).
- [x] Evitar secrets em appsettings versionado (`appsettings.Production.json` tem `Jwt:Key=""`, `Storage:AzureConnectionString=""`, etc.).

## Application Insights

- [x] Avaliar inclusão.
- [x] Configurar telemetria — **opt-in**: só liga quando `ApplicationInsights:ConnectionString` ou `APPLICATIONINSIGHTS_CONNECTION_STRING` está definida.
- [x] Documentar variável de conexão (`docs/cloud-azure.md` seção 5).

## Azure Service Bus — **DEFERIDO**

Justificativa: hoje a Application não publica `IntegrationEvent`. Domain dispara `DomainEvent` em memória, consumido só dentro do mesmo agregado. Criar `IIntegrationEventPublisher` no-op só "para deixar preparado" violaria a preferência do CLAUDE.md ("evitar abstrações inúteis"). Roadmap registrado em `docs/cloud-azure.md` seção 10.

Eventos candidatos (futuro):

- [N/A] OrderCreated
- [N/A] PaymentApproved
- [N/A] OrderCanceled
- [N/A] ProductStockChanged

Tarefas (futuras, fora desta fase):

- [N/A] Criar abstração `IIntegrationEventPublisher`.
- [N/A] Implementação fake/local in-memory.
- [N/A] `AzureServiceBusEventPublisher` em Infrastructure.
- [N/A] Outbox pattern para garantia transacional.

## Redis / Azure Cache for Redis — **DEFERIDO**

Justificativa: nenhum hot path identificado hoje justifica cache. Catálogo é leve, carrinho persiste em Postgres. Adicionar `ICacheService` agora seria abstração sem consumidor real. Roadmap em `docs/cloud-azure.md` seção 10.

- [N/A] Avaliar se Redis é necessário agora — **Não.**
- [N/A] Implementar `ICacheService` quando houver consumidor real.

## Observabilidade

- [x] Logs estruturados (Serilog console + `Enrich.FromLogContext`).
- [x] Health check PostgreSQL (`AddNpgSql` em `Program.cs`).
- [x] Health check Storage (`LocalStorageHealthCheck` para Local; `AddAzureBlobStorage` para AzureBlob).
- [x] Health check API (`/health/live` retorna 200 sem dependências).
- [x] CorrelationId (`CorrelationIdMiddleware`: lê/gera `X-Correlation-Id`, ecoa na resposta, enriquece Serilog).
- [x] Não expor detalhes sensíveis em logs (`GlobalExceptionHandler` da Fase 5 mapeia para ProblemDetails; stack traces só em Development).

## Critérios de aceite

- [x] API continua rodando localmente (Dockerfile inalterado em comportamento; `docker compose up` continua funcionando).
- [x] Docker continua funcionando (validado durante a Fase 6; sem regressão estrutural).
- [x] Configurações sensíveis vêm de environment variables (matriz completa em `docs/cloud-azure.md` seção 2; `.env.example` na raiz).
- [x] Blob Storage está abstraído (provider configurável; Local default em dev, AzureBlob em prod via env).
- [x] Recursos cloud não poluem domínio (zero alteração em `src/Store.Domain` e `src/Store.Application`).
- [x] README explica como configurar em cloud (delegado para `docs/cloud-azure.md` — README completo é entregável da Fase 8).

## Decisões técnicas (Fase 7)

```text
Data: 2026-05-12
Decisão: Migration aplicada fora do processo de boot (não rodar MigrateAsync no startup em prod).
Motivo:  Em scale-out (App Service Plan com múltiplas instâncias, Container Apps com replicas > 1),
         vários processos competem para aplicar a migration. Pode causar race condition no schema.
         Recomendação Microsoft: aplicar via pipeline CI/CD ou job dedicado.
Impacto: Documentado o comando `dotnet ef database update --connection ...` em docs/cloud-azure.md.
         Local/Testes continuam usando MigrateAsync no PostgresFixture (1 processo, sem race).
```

```text
Data: 2026-05-12
Decisão: ForwardedHeaders é opt-in via configuração (ForwardedHeaders:Enabled=true) ou env var
         (ASPNETCORE_FORWARDEDHEADERS_ENABLED=true).
Motivo:  Em dev local sem proxy, ligar ForwardedHeaders pode causar comportamentos inesperados
         se o cliente injetar X-Forwarded-* maliciosamente. Default off mantém Fase 5 intacta;
         appsettings.Production.json liga por padrão.
Impacto: Operador precisa garantir que App Service / Container Apps configuram a env var (ou que
         o appsettings.Production.json esteja em uso). KnownNetworks/KnownProxies limpos —
         confiar em qualquer proxy é aceitável atrás de App Service/Container Apps por padrão.
```

```text
Data: 2026-05-12
Decisão: Application Insights é opt-in via connection string.
Motivo:  Em dev sem env var, AddApplicationInsightsTelemetry não é chamado — zero overhead,
         zero outbound. Em prod, basta setar APPLICATIONINSIGHTS_CONNECTION_STRING.
Impacto: Nenhuma alteração de comportamento em dev/teste. Em prod, telemetria automática
         (requests, dependencies, exceptions).
```

```text
Data: 2026-05-12
Decisão: Health check `azure-blob` registrado em Program.cs (não em Infrastructure).
Motivo:  Pacote `AspNetCore.HealthChecks.Azure.Storage.Blobs` vive em Store.Api (consistente
         com `AspNetCore.HealthChecks.NpgSql` já lá da Fase 5). Trazer para Infrastructure
         exigiria adicionar dependência sem benefício de coesão.
Impacto: BlobServiceClient já é registrado por Infrastructure quando Provider=AzureBlob; o
         health check resolve via DI (`sp => sp.GetRequiredService<BlobServiceClient>()`).
         Só registrado quando provider=AzureBlob E connection string preenchida (falha-segura).
```

```text
Data: 2026-05-12
Decisão: Service Bus e Redis deferidos (não criar abstrações sem consumidor).
Motivo:  CLAUDE.md "Evitar abstrações inúteis" + regra do plano "Não criar features novas".
         Application ainda não publica IntegrationEvent; nenhum endpoint identificado como
         hot path para cache. Adicionar IEventBus/ICache no-op só por simetria adicionaria
         peso para nada.
Impacto: Roadmap registrado em docs/cloud-azure.md seção 10. Quando houver consumidor real (ex.: dashboard
         de pedidos, notificação por email, listing público de produtos com alta carga), abstração
         + implementação entram em fase nova ou direto na Fase 8.
```

```text
Data: 2026-05-12
Decisão: CorrelationIdMiddleware via Serilog LogContext.
Motivo:  Header propagável + integração transparente com qualquer sink (Console hoje, App Insights
         amanhã). Mais simples que registrar um Activity custom.
Impacto: Logs estruturados agora carregam {CorrelationId}. Requisição sem header recebe GUID32.
         Resposta sempre traz X-Correlation-Id (útil para suporte/observabilidade end-to-end).
```

## Prompt para o Claude Code

```text
Implemente a Fase 7 de preparação para Azure.

Não crie infraestrutura real na Azure.
Prepare a aplicação para Azure App Service ou Container Apps, Azure Database for PostgreSQL, Azure Blob Storage e, se fizer sentido, Application Insights e Service Bus.
Mantenha tudo configurável por variáveis de ambiente.
Atualize documentação, checklists e 99-PROGRESSO.md.
```
