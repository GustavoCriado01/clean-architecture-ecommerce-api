using Store.Domain.Admin;

namespace Store.Application.Abstractions.Auditing;

/// <summary>
/// Registra eventos de acesso/autenticação administrativa. Diferente do
/// <see cref="IAdminAuditLogger"/> (que apenas encena e entra na transação do
/// caller), aqui o evento é <b>persistido imediatamente</b> em sua própria
/// gravação — login falho/negado precisa ser registrado mesmo quando a operação
/// principal lança/aborta. Resiliente: uma falha ao logar nunca quebra o fluxo.
/// O e-mail informado é mascarado antes de persistir.
/// </summary>
public interface IAdminAccessLogger
{
    Task LogAsync(
        AdminAccessEvent @event,
        string? emailAttempted = null,
        Guid? adminUserId = null,
        string? reasonCode = null,
        CancellationToken cancellationToken = default);
}
