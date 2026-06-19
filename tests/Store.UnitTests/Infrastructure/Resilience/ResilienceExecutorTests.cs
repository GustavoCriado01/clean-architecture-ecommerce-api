using Microsoft.Extensions.DependencyInjection;
using Polly.Timeout;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Infrastructure.Services.Resilience;

namespace Store.UnitTests.Infrastructure.Resilience;

/// <summary>
/// Resiliência de integrações externas (ADR-039): retry só em transitórios,
/// erros permanentes não re-tentados, e timeout total da pipeline.
/// </summary>
public class ResilienceExecutorTests
{
    private static IResilienceExecutor Build(ExternalIntegrationsOptions options)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddExternalResiliencePipelines(options);
        services.AddSingleton<IResilienceExecutor, ResilienceExecutor>();
        return services.BuildServiceProvider().GetRequiredService<IResilienceExecutor>();
    }

    [Fact]
    public async Task TransientError_IsRetried_UntilSuccess()
    {
        var options = new ExternalIntegrationsOptions
        {
            ShipmentCreation = new ResiliencePolicyOptions
            {
                TimeoutSeconds = 30,
                RetryCount = 3,
                BackoffBaseMs = 1,
                CircuitBreaker = new CircuitBreakerOptions { Enabled = false },
            },
        };
        var executor = Build(options);

        var attempts = 0;
        var result = await executor.ExecuteAsync(
            ResiliencePipelines.ShipmentCreation, "test",
            _ =>
            {
                attempts++;
                if (attempts < 3) throw new TransientIntegrationException("falha transitória");
                return Task.FromResult("ok");
            },
            CancellationToken.None);

        result.Should().Be("ok");
        attempts.Should().Be(3); // 1 inicial + 2 retries
    }

    [Fact]
    public async Task PermanentError_IsNotRetried()
    {
        var options = new ExternalIntegrationsOptions
        {
            ShipmentCreation = new ResiliencePolicyOptions
            {
                TimeoutSeconds = 30,
                RetryCount = 3,
                BackoffBaseMs = 1,
                CircuitBreaker = new CircuitBreakerOptions { Enabled = false },
            },
        };
        var executor = Build(options);

        var attempts = 0;
        var act = () => executor.ExecuteAsync<string>(
            ResiliencePipelines.ShipmentCreation, "test",
            _ =>
            {
                attempts++;
                throw new InvalidOperationException("erro permanente");
            },
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        attempts.Should().Be(1); // sem retry para erro permanente
    }

    [Fact]
    public async Task Timeout_AbortsLongOperation()
    {
        var options = new ExternalIntegrationsOptions
        {
            ShippingQuote = new ShippingQuoteResilienceOptions
            {
                TimeoutSeconds = 1,
                RetryCount = 0,
                CircuitBreaker = new CircuitBreakerOptions { Enabled = false },
            },
        };
        var executor = Build(options);

        var act = () => executor.ExecuteAsync<string>(
            ResiliencePipelines.ShippingQuote, "test",
            async token =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), token);
                return "tarde demais";
            },
            CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutRejectedException>();
    }
}
