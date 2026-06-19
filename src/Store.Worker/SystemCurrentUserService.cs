using Store.Application.Abstractions.Services;

namespace Store.Worker;

/// <summary>
/// Implementação de <see cref="ICurrentUserService"/> usada quando o código
/// roda fora de uma requisição HTTP (jobs Hangfire). Identifica o "sistema"
/// como autor das transições registradas em histórico.
/// </summary>
internal sealed class SystemCurrentUserService : ICurrentUserService
{
    public Guid? UserId => null;
    public string? UserEmail => null;
    public string? UserRole => "System";
    public bool IsAuthenticated => false;
}
