using Store.Application.Abstractions.Services;

namespace Store.UnitTests.Application._Infra;

/// <summary>
/// <see cref="IResilienceExecutor"/> de teste: executa a ação diretamente, sem
/// timeout/retry/circuit breaker. Mantém os testes de aplicação focados na LÓGICA
/// do chamador (fallback/reconciliação/issue) — a política Polly é testada à parte.
/// </summary>
internal sealed class PassthroughResilienceExecutor : IResilienceExecutor
{
    public Task<T> ExecuteAsync<T>(
        string pipelineName,
        string operation,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken) => action(cancellationToken);

    public Task ExecuteAsync(
        string pipelineName,
        string operation,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken) => action(cancellationToken);
}
