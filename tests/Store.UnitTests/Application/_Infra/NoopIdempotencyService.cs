using Store.Application.Abstractions.Services;

namespace Store.UnitTests.Application._Infra;

/// <summary>
/// <see cref="IIdempotencyService"/> de teste: sempre "Started" (deixa o handler
/// processar normalmente). Os cenários de idempotência real são cobertos por testes
/// de integração com banco; os testes de aplicação focam a lógica do handler.
/// </summary>
internal sealed class NoopIdempotencyService : IIdempotencyService
{
    public Task<IdempotencyBeginResult> BeginAsync(
        string scope, string key, string? requestHash, CancellationToken cancellationToken) =>
        Task.FromResult(new IdempotencyBeginResult(IdempotencyOutcome.Started));

    public Task CompleteAsync(
        string scope, string key, string referenceType, Guid referenceId, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task FailAsync(string scope, string key, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

/// <summary><see cref="IIdempotencyContext"/> de teste: sem header (usa fallback do handler).</summary>
internal sealed class NullIdempotencyContext : IIdempotencyContext
{
    public string? Key => null;
}
