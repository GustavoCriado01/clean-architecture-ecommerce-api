namespace Store.Application.Abstractions.Services;

/// <summary>
/// Ponto de entrada único para envio de e-mail no resto da aplicação. Cria um
/// <see cref="Store.Domain.Emails.EmailLog"/> em estado Pending e enfileira o
/// processamento assíncrono (Hangfire). Nunca bloqueia o request esperando o
/// provider — o envio real acontece no worker.
/// </summary>
public interface IEmailDispatcher
{
    /// <summary>
    /// Registra e enfileira um e-mail. Retorna o Id do <c>EmailLog</c> criado.
    /// O <paramref name="model"/> é serializado e usado pelo worker para
    /// renderizar o template no momento do envio.
    /// </summary>
    /// <param name="dedupeKey">
    /// Chave opcional de deduplicação (ADR-039). Quando informada e já houver um
    /// e-mail ativo (Pending/Sent) com a mesma chave, o envio é IGNORADO (idempotente).
    /// </param>
    Task<Guid> EnqueueAsync(
        string templateKey,
        string to,
        IDictionary<string, string> model,
        string? correlationId,
        CancellationToken cancellationToken,
        string? dedupeKey = null);
}
