namespace Store.Application.Abstractions.Services;

/// <summary>
/// Executa uma operação de integração externa sob uma pipeline de resiliência
/// nomeada (timeout + retry com backoff/jitter + circuit breaker) — ADR-039.
/// A pipeline aplica a política; a DECISÃO de fallback/issue/reconciliação fica
/// com o chamador (que captura a falha após o esgotamento). Emite logs
/// estruturados (provider/operação/duração/resultado/timeout) sem dados sensíveis.
/// </summary>
public interface IResilienceExecutor
{
    Task<T> ExecuteAsync<T>(
        string pipelineName,
        string operation,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken);

    Task ExecuteAsync(
        string pipelineName,
        string operation,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken);
}

/// <summary>Nomes das pipelines de resiliência (ADR-039). Fonte única para registro e uso.</summary>
public static class ResiliencePipelines
{
    public const string ShippingQuote = "shipping-quote";
    public const string ShipmentCreation = "shipment-creation";
    public const string Payment = "payment";
    public const string Refund = "refund";
    public const string Email = "email";
    public const string Storage = "storage";
    public const string ZipCode = "zipcode";
}
