using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Store.Application.Abstractions.Services;
using Store.Application.Common;

namespace Store.Infrastructure.Services.Resilience;

/// <summary>
/// Registra as pipelines de resiliência nomeadas (ADR-039) a partir da configuração
/// "ExternalIntegrations". Ordem das estratégias: Timeout (mais externo, total) →
/// Retry (backoff exponencial + jitter, só transitórios) → Circuit Breaker (mais
/// interno, vê cada tentativa).
/// </summary>
internal static class ResiliencePipelineRegistration
{
    public static IServiceCollection AddExternalResiliencePipelines(
        this IServiceCollection services,
        ExternalIntegrationsOptions options)
    {
        Register(services, ResiliencePipelines.ShippingQuote, options.ShippingQuote);
        Register(services, ResiliencePipelines.ShipmentCreation, options.ShipmentCreation);
        Register(services, ResiliencePipelines.Payment, options.Payment);
        Register(services, ResiliencePipelines.Refund, options.Refund);
        Register(services, ResiliencePipelines.Email, options.Email);
        Register(services, ResiliencePipelines.Storage, options.Storage);
        Register(services, ResiliencePipelines.ZipCode, options.ZipCode);
        return services;
    }

    private static void Register(IServiceCollection services, string name, ResiliencePolicyOptions opt)
    {
        opt.Normalize();
        services.AddResiliencePipeline(name, builder =>
        {
            // Timeout TOTAL (engloba todas as tentativas) — mais externo.
            builder.AddTimeout(TimeSpan.FromSeconds(opt.TimeoutSeconds));

            if (opt.RetryCount > 0)
            {
                builder.AddRetry(new RetryStrategyOptions
                {
                    ShouldHandle = new PredicateBuilder().Handle<Exception>(TransientError.IsTransient),
                    MaxRetryAttempts = opt.RetryCount,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = TimeSpan.FromMilliseconds(opt.BackoffBaseMs),
                });
            }

            if (opt.CircuitBreaker.Enabled)
            {
                builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
                {
                    ShouldHandle = new PredicateBuilder().Handle<Exception>(TransientError.IsTransient),
                    FailureRatio = opt.CircuitBreaker.FailureRatio,
                    MinimumThroughput = Math.Max(2, opt.CircuitBreaker.MinimumThroughput),
                    SamplingDuration = TimeSpan.FromSeconds(Math.Max(1, opt.CircuitBreaker.SamplingDurationSeconds)),
                    BreakDuration = TimeSpan.FromSeconds(Math.Max(1, opt.CircuitBreaker.BreakDurationSeconds)),
                });
            }
        });
    }
}
