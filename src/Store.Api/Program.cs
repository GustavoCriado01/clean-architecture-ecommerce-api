using System.Text;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Store.Api.Auth;
using Store.Api.ExceptionHandling;
using Store.Api.Middleware;
using Store.Api.Settings;
using Store.Application;
using Store.Application.Abstractions.Services;
using Store.Infrastructure;
using Store.Infrastructure.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext());

// ---- Options ----
builder.Services.AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<CorsSettings>()
    .Bind(builder.Configuration.GetSection(CorsSettings.SectionName));

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
var corsSettings = builder.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();

// ---- Auth ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, HttpCurrentUserService>();
builder.Services.AddSingleton<JwtTokenService>();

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
builder.Services.AddControllers();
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

var app = builder.Build();

if (forwardedHeadersEnabled)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<CorrelationIdMiddleware>();

app.UseExceptionHandler();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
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
