using Hangfire;
using Hangfire.Common;
using Hangfire.States;

namespace Store.IntegrationTests.Infrastructure.Fakes;

/// <summary>
/// Substitui o <see cref="IBackgroundJobClient"/> real nos testes de integração.
/// Os testes não rodam o Worker nem precisam do schema Hangfire no Postgres —
/// o que importa é que o <c>EmailLog</c> Pending seja criado pelo dispatcher.
/// O enfileiramento vira um no-op que devolve um id fake.
/// </summary>
public sealed class NoOpBackgroundJobClient : IBackgroundJobClient
{
    public string Create(Job job, IState state) => Guid.NewGuid().ToString("N");

    public bool ChangeState(string jobId, IState state, string expectedState) => true;
}
