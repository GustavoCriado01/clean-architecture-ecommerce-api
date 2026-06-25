using System.Text;
using System.Text.Json.Serialization;
using Azure.Storage.Blobs;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Store.Api.Auth;
using Store.Api.Auth.Authorization;
using Store.Api.ExceptionHandling;
using Store.Api.Middleware;
using Store.Api.RateLimiting;
using Store.Api.Settings;
using Store.Application;
using Store.Application.Abstractions.Services;
using Store.Infrastructure;
using Store.Infrastructure.Observability;
using Store.Infrastructure.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        // ADR-049: arquivo JSONL (CompactJsonFormatter) + sanitização + enriquecimento.
        .AddStructuredFileLogging(context.Configuration, "logs/backend-.jsonl"));

// ---- Options ----
builder.Services.AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<CorsSettings>()
    .Bind(builder.Configuration.GetSection(CorsSettings.SectionName));
builder.Services.AddOptions<AdminSeedOptions>()
    .Bind(builder.Configuration.GetSection(AdminSeedOptions.SectionName));
builder.Services.AddOptions<RateLimitingOptions>()
    .Bind(builder.Configuration.GetSection(RateLimitingOptions.SectionName));
builder.Services.AddOptions<SecurityHeaderOptions>()
    .Bind(builder.Configuration.GetSection(SecurityHeaderOptions.SectionName));

// LGPD / Privacidade (ADR-045): versões de termos/política + frase de confirmação.
builder.Services.AddOptions<Store.Application.Common.PrivacyOptions>()
    .Bind(builder.Configuration.GetSection(Store.Application.Common.PrivacyOptions.SectionName));

// Feature Flags / Kill Switch (ADR-046).
builder.Services.AddOptions<Store.Application.Common.FeatureFlagOptions>()
    .Bind(builder.Configuration.GetSection(Store.Application.Common.FeatureFlagOptions.SectionName));

// Exportação de dados do Admin (ADR-047).
builder.Services.AddOptions<Store.Application.Common.AdminExportOptions>()
    .Bind(builder.Configuration.GetSection(Store.Application.Common.AdminExportOptions.SectionName));

var rateLimitingOptions = builder.Configuration.GetSection(RateLimitingOptions.SectionName)
    .Get<RateLimitingOptions>() ?? new RateLimitingOptions();
builder.Services.AddStoreRateLimiting(rateLimitingOptions);

var securityOptions = builder.Configuration.GetSection(SecurityHeaderOptions.SectionName)
    .Get<SecurityHeaderOptions>() ?? new SecurityHeaderOptions();

// Limite global do corpo da requisição (Kestrel). Endpoints de upload elevam o
// próprio limite via [RequestSizeLimit]. Default 1 MB para JSON.
var maxBodyBytes = builder.Configuration.GetValue<long?>("RequestLimits:MaxBodyBytes") ?? 1_048_576;
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxBodyBytes);

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
var corsSettings = builder.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();

// ---- Auth ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, HttpCurrentUserService>();
builder.Services.AddScoped<Store.Application.Abstractions.Auditing.IAdminAuditContext, AdminAuditContext>();
builder.Services.AddScoped<Store.Application.Abstractions.Auditing.IAdminAccessContext, AdminAccessContext>();
// Idempotência de requisição (ADR-040): lê o header Idempotency-Key.
builder.Services.AddScoped<Store.Application.Abstractions.Services.IIdempotencyContext, HttpIdempotencyContext>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddHostedService<AdminSeedHostedService>();
builder.Services.AddHostedService<Store.Api.FeatureFlags.FeatureFlagSeedHostedService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = string.IsNullOrWhiteSpace(jwtSettings.Key)
                ? new SymmetricSecurityKey(new byte[64])
                : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ClockSkew = TimeSpan.Zero,
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", p => p.RequireAuthenticatedUser().RequireRole("Admin"));
    options.AddPolicy("CustomerOrAdmin", p => p.RequireAuthenticatedUser().RequireRole("Customer", "Admin"));
});

// RBAC por permissão: policies "perm:{Permission}" são materializadas sob demanda
// pelo PermissionPolicyProvider (demais policies caem no provider padrão).
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

// Registra tentativas de acesso negado (401/403) a rotas /api/admin/* no AdminAccessLog.
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AccessLoggingAuthorizationResultHandler>();

// ---- CORS ----
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(p =>
    {
        if (corsSettings.AllowedOrigins.Length == 0)
        {
            p.DisallowCredentials();
            return;
        }
        p.WithOrigins(corsSettings.AllowedOrigins)
         .AllowAnyMethod()
         .AllowAnyHeader();
    });
});

// ---- MVC + Swagger ----
builder.Services.AddControllers(options =>
    {
        // Bloqueia admins com senha temporária pendente (exceto endpoints marcados).
        options.Filters.Add<MustChangePasswordActionFilter>();
    })
    .AddJsonOptions(options =>
    {
        // Serializa enums como string ("Paid", "Approved"). Os filtros via
        // query string continuam aceitando string OU número porque o binding
        // padrão do ASP.NET sempre tenta ambos.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Store API",
        Version = "v1",
        Description = "Backend de e-commerce — Fase 5 (API REST)."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        Description = "Cole apenas o token (sem o prefixo 'Bearer ')."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
        }] = Array.Empty<string>()
    });
});

// ---- Forwarded Headers (App Service / Container Apps atrás de proxy) ----
var forwardedHeadersEnabled = builder.Configuration.GetValue<bool?>("ForwardedHeaders:Enabled")
    ?? string.Equals(
        Environment.GetEnvironmentVariable("ASPNETCORE_FORWARDEDHEADERS_ENABLED"),
        "true",
        StringComparison.OrdinalIgnoreCase);

if (forwardedHeadersEnabled)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

// ---- Application Insights (opt-in via connection string) ----
var appInsightsConnection = builder.Configuration["ApplicationInsights:ConnectionString"]
    ?? Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING");

if (!string.IsNullOrWhiteSpace(appInsightsConnection))
{
    builder.Services.AddApplicationInsightsTelemetry(options =>
        options.ConnectionString = appInsightsConnection);
}

// ---- Health Checks ----
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

var healthChecksBuilder = builder.Services.AddHealthChecks()
    .AddNpgSql(
        connectionString ?? string.Empty,
        name: "postgres",
        tags: new[] { "ready", "db" })
    .AddInfrastructureHealthChecks();

var storageProvider = builder.Configuration.GetValue<StorageProvider?>(
    $"{StorageOptions.SectionName}:{nameof(StorageOptions.Provider)}") ?? StorageProvider.Local;
var azureStorageConnection = builder.Configuration[
    $"{StorageOptions.SectionName}:{nameof(StorageOptions.AzureConnectionString)}"];

if (storageProvider == StorageProvider.AzureBlob && !string.IsNullOrWhiteSpace(azureStorageConnection))
{
    healthChecksBuilder.AddAzureBlobStorage(
        clientFactory: sp => sp.GetRequiredService<BlobServiceClient>(),
        optionsFactory: null,
        name: "azure-blob",
        failureStatus: null,
        tags: new[] { "ready", "storage" },
        timeout: null);
}

// ---- Application + Infrastructure ----
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

// ---- Hangfire (apenas CLIENTE) -----------------------------------------------
// A API só ENFILEIRA jobs de e-mail (IEmailDispatcher → fila "emails"); quem
// processa é o Store.Worker. Por isso não há AddHangfireServer aqui. Usa a
// mesma connection string / schema do Worker.
builder.Services.AddHangfire(config =>
{
    config.SetDataCompatibilityLevel(CompatibilityLevel.Version_180);
    config.UseSimpleAssemblyNameTypeSerializer();
    config.UseRecommendedSerializerSettings();
    config.UsePostgreSqlStorage(opt =>
    {
        opt.UseNpgsqlConnection(connectionString);
    }, new PostgreSqlStorageOptions
    {
        SchemaName = "hangfire",
        PrepareSchemaIfNecessary = true,
    });
});

var app = builder.Build();

// DEV: aplica migrações pendentes no startup, para facilitar o ciclo local
// (sem precisar rodar `dotnet ef database update` à mão). HML/PRD NÃO
// auto-migram — a migração deve ser parte do pipeline de deploy (ponto de
// melhoria futura; ver docs/RELATORIO-CORRECOES-AUDITORIA.md).
if (app.Environment.IsDevelopment())
{
    using var migrationScope = app.Services.CreateScope();
    migrationScope.ServiceProvider
        .GetRequiredService<Store.Infrastructure.Persistence.StoreDbContext>()
        .Database.Migrate();
}

if (forwardedHeadersEnabled)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (securityOptions.Hsts)
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Local storage provider: serve os arquivos gravados em disco sob /uploads,
// para que admin/storefront consigam exibir as imagens em desenvolvimento.
// Em CloudflareR2/AzureBlob as URLs são públicas e não passam por aqui.
if (storageProvider == StorageProvider.Local)
{
    var localBasePath = builder.Configuration[
        $"{StorageOptions.SectionName}:{nameof(StorageOptions.LocalBasePath)}"] ?? "./storage";
    var fullStoragePath = Path.GetFullPath(localBasePath);
    Directory.CreateDirectory(fullStoragePath);

    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(fullStoragePath),
        RequestPath = "/uploads",
    });
}

app.UseRouting();
app.UseRateLimiter();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});

app.Run();

public partial class Program { }
