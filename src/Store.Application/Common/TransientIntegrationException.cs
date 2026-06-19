namespace Store.Application.Common;

/// <summary>
/// Sinaliza uma falha TRANSITÓRIA de um provider externo (5xx/429/timeout/rede) —
/// ADR-039. Providers/fakes lançam isto para que a pipeline de resiliência
/// (<see cref="Abstractions.Services.IResilienceExecutor"/>) faça retry. Falhas
/// PERMANENTES (400/401/403/regra) devem ser retornadas como dado/erro normal,
/// nunca como esta exceção.
/// </summary>
public sealed class TransientIntegrationException : Exception
{
    public TransientIntegrationException(string message) : base(message) { }
    public TransientIntegrationException(string message, Exception innerException)
        : base(message, innerException) { }
}
