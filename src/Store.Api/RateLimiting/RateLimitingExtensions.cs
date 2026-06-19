using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Store.Api.Settings;

namespace Store.Api.RateLimiting;

/// <summary>
/// Configura o rate limiting nativo do ASP.NET Core: políticas nomeadas de
/// janela fixa particionadas por IP, mais um limite global brando para tráfego
/// anônimo. Rejeições retornam <b>429</b> em <c>application/problem+json</c> com
/// <c>Retry-After</c> — mesmo padrão do cooldown de reenvio de e-mail.
/// </summary>
internal static class RateLimitingExtensions
{
    public static IServiceCollection AddStoreRateLimiting(
        this IServiceCollection services,
        RateLimitingOptions options)
    {
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = async (context, token) =>
            {
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var ra)
                    ? (int)Math.Ceiling(ra.TotalSeconds)
                    : 60;

                var response = context.HttpContext.Response;
                response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                response.ContentType = "application/problem+json";

                var problem = new
                {
                    type = "https://datatracker.ietf.org/doc/html/rfc6585#section-4",
                    title = "Muitas tentativas",
                    status = StatusCodes.Status429TooManyRequests,
                    detail = "Você fez muitas tentativas em pouco tempo. Tente novamente em instantes.",
                    code = "rate_limited",
                    retryAfterSeconds = retryAfter,
                };
                await response.WriteAsJsonAsync(problem, token);
            };

            AddPolicy(limiter, RateLimitingOptions.CustomerLoginPolicy, options.Enabled, options.CustomerLogin);
            AddPolicy(limiter, RateLimitingOptions.AdminLoginPolicy, options.Enabled, options.AdminLogin);
            AddPolicy(limiter, RateLimitingOptions.PasswordResetPolicy, options.Enabled, options.PasswordReset);
            AddPolicy(limiter, RateLimitingOptions.EmailResendPolicy, options.Enabled, options.EmailResend);
            AddPolicy(limiter, RateLimitingOptions.CartRecoverPolicy, options.Enabled, options.CartRecover);

            if (options.Enabled)
            {
                limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                    RateLimitPartition.GetFixedWindowLimiter(IpKey(ctx), _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = options.GlobalAnon.PermitLimit,
                        Window = TimeSpan.FromSeconds(options.GlobalAnon.WindowSeconds),
                        QueueLimit = 0,
                    }));
            }
        });

        return services;
    }

    private static void AddPolicy(
        RateLimiterOptions limiter,
        string name,
        bool enabled,
        RateLimitPolicy policy)
    {
        limiter.AddPolicy(name, context =>
        {
            var key = IpKey(context);
            if (!enabled)
                return RateLimitPartition.GetNoLimiter(key);

            return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = policy.PermitLimit,
                Window = TimeSpan.FromSeconds(policy.WindowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
        });
    }

    // Particiona pelo IP do cliente. Atrás de proxy, depende de ForwardedHeaders
    // (opt-in) para não agrupar todo o tráfego sob o IP do proxy.
    private static string IpKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
