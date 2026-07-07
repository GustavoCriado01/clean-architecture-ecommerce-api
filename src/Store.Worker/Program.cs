using Hangfire;
using Hangfire.PostgreSql;
using Serilog;
using Store.Application;
using Store.Application.Abstractions.Services;
using Store.Infrastructure;
using Store.Infrastructure.Observability;
using Store.Worker;
using Store.Worker.Hangfire;
using Store.Worker.Jobs;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        // ADR-049: arquivo JSONL próprio do Worker + sanitização + enriquecimento.
        .AddStructuredFileLogging(context.Configuration, "logs/worker-.jsonl"));

// Application + Infrastructure compartilham o mesmo DbContext + repos do Api.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Sem HttpContext aqui — registra os stubs "System" dos contextos que, na API, vêm do
// IHttpContextAccessor. Sem eles o container não resolve AdminAuditLogger (falha de DI).
builder.Services.AddSingleton<ICurrentUserService, SystemCurrentUserService>();
builder.Services.AddScoped<Store.Application.Abstractions.Auditing.IAdminAuditContext, SystemAdminAuditContext>();
builder.Services.AddScoped<Store.Application.Abstractions.Auditing.IAdminAccessContext, SystemAdminAccessContext>();
builder.Services.AddScoped<Store.Application.Abstractions.Services.IIdempotencyContext, SystemIdempotencyContext>();

// ---- Hangfire ---------------------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' não configurada.");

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

builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = Math.Max(1, Environment.ProcessorCount);
    // "emails" tem prioridade: e-mails transacionais saem antes dos jobs
    // recorrentes. "default" cobre tudo que não declara fila explícita.
    options.Queues = new[] { "emails", "default" };
});

// ADR-049: correlationId + logs de início/fim/falha para TODO job (filtro global).
builder.Services.AddSingleton<CorrelationJobFilter>();
// ADR-041: filtro global que gera alerta operacional quando um job falha.
builder.Services.AddSingleton<JobFailureAlertFilter>();

var app = builder.Build();
app.UseSerilogRequestLogging();

// Correlação primeiro (envolve a execução); depois o alerta de falha.
GlobalJobFilters.Filters.Add(app.Services.GetRequiredService<CorrelationJobFilter>());
GlobalJobFilters.Filters.Add(app.Services.GetRequiredService<JobFailureAlertFilter>());

// Dashboard. Em prod, exige basic-auth via env vars Hangfire__Dashboard__*.
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[]
    {
        new HangfireDashboardAuthFilter(
            app.Configuration["Hangfire:Dashboard:Username"],
            app.Configuration["Hangfire:Dashboard:Password"],
            allowAnonymous: app.Environment.IsDevelopment()),
    },
});

// ---- Recurring jobs ---------------------------------------------------------
var brasilTz = TimeZoneInfo.FindSystemTimeZoneById(
    OperatingSystem.IsWindows() ? "E. South America Standard Time" : "America/Sao_Paulo");
var threshold = builder.Configuration.GetValue<int?>("Jobs:LowStockThreshold") ?? 5;

RecurringJob.AddOrUpdate<LowStockReportJob>(
    "low-stock-daily",
    job => job.RunAsync(threshold, CancellationToken.None),
    "0 6 * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

RecurringJob.AddOrUpdate<CommercialSummaryJob>(
    "commercial-summary-daily",
    job => job.RunAsync(CancellationToken.None),
    "0 22 * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Reserva de estoque: expira reservas vencidas a cada minuto (libera disponível).
RecurringJob.AddOrUpdate<InventoryReservationCleanupJob>(
    "inventory-reservation-cleanup",
    job => job.RunAsync(CancellationToken.None),
    "* * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Recuperação de carrinho abandonado: a cada 30 min varre carrinhos elegíveis e
// enfileira o e-mail de recuperação. A regra de abandono/idempotência fica no
// serviço (Jobs:AbandonedCart). Pode ser desligado por config (Enabled=false).
RecurringJob.AddOrUpdate<AbandonedCartRecoveryJob>(
    "abandoned-cart-recovery",
    job => job.RunAsync(CancellationToken.None),
    "*/30 * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// ---- Resiliência operacional (ADR-034/035) ----------------------------------
// Expira pedidos sem pagamento (a cada 5 min).
RecurringJob.AddOrUpdate<ExpireAwaitingPaymentOrdersJob>(
    "expire-awaiting-payment-orders",
    job => job.RunAsync(CancellationToken.None),
    "*/5 * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Reprocessa criação de frete com falha (a cada 5 min, com backoff por RetryCount).
RecurringJob.AddOrUpdate<RetryShipmentCreationJob>(
    "retry-shipment-creation",
    job => job.RunAsync(CancellationToken.None),
    "*/5 * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Mantém o token do Melhor Envio válido proativamente (ADR-054), diariamente às 4h.
RecurringJob.AddOrUpdate<MelhorEnvioTokenRefreshJob>(
    "melhor-envio-token-refresh",
    job => job.RunAsync(CancellationToken.None),
    "0 4 * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Re-tenta estornos pendentes/falhos (a cada 10 min).
RecurringJob.AddOrUpdate<RetryFailedRefundsJob>(
    "retry-failed-refunds",
    job => job.RunAsync(CancellationToken.None),
    "*/10 * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Reconcilia cobranças incertas (timeout/transitório) consultando o provider (ADR-039).
RecurringJob.AddOrUpdate<RetryPaymentReconciliationJob>(
    "reconcile-pending-payments",
    job => job.RunAsync(CancellationToken.None),
    "*/5 * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Detecta e atualiza alertas operacionais (ADR-041), cron configurável.
var alertsCron = builder.Configuration["OperationalAlerts:DetectionJobCron"] ?? "*/15 * * * *";
RecurringJob.AddOrUpdate<DetectOperationalAlertsJob>(
    "detect-operational-alerts",
    job => job.RunAsync(CancellationToken.None),
    alertsCron,
    new RecurringJobOptions { TimeZone = brasilTz });

// Limpa registros de idempotência expirados (ADR-040), 1x por hora.
RecurringJob.AddOrUpdate<CleanupIdempotencyRecordsJob>(
    "cleanup-idempotency-records",
    job => job.RunAsync(CancellationToken.None),
    "15 * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Detecta pedidos presos em status intermediário (de hora em hora).
RecurringJob.AddOrUpdate<DetectStuckOrdersJob>(
    "detect-stuck-orders",
    job => job.RunAsync(CancellationToken.None),
    "0 * * * *",
    new RecurringJobOptions { TimeZone = brasilTz });

// Fechamento financeiro do dia anterior (ADR-042). O job é sempre registrado, mas
// só EXECUTA se FinancialReconciliation:DailyJob:Enabled=true (a checagem é interna).
var finReconCron = builder.Configuration["FinancialReconciliation:DailyJob:Cron"] ?? "0 4 * * *";
RecurringJob.AddOrUpdate<FinancialReconciliationDailyJob>(
    "financial-reconciliation-daily",
    job => job.RunAsync(CancellationToken.None),
    finReconCron,
    new RecurringJobOptions { TimeZone = brasilTz });

// Job diário de consistência (ADR-043): catch-all idempotente + detecção/escalonamento.
// Sempre registrado; só EXECUTA se ConsistencyCheck:Enabled=true (checagem interna).
var consistencyCron = builder.Configuration["ConsistencyCheck:Cron"] ?? "0 3 * * *";
RecurringJob.AddOrUpdate<DailyConsistencyCheckJob>(
    "daily-consistency-check",
    job => job.RunAsync(CancellationToken.None),
    consistencyCron,
    new RecurringJobOptions { TimeZone = brasilTz });

app.MapGet("/health", () => Results.Ok("Healthy"));

app.Run();
