namespace Store.Domain.Emails;

/// <summary>
/// Ciclo de vida de um <see cref="EmailLog"/>.
/// <list type="bullet">
/// <item><see cref="Pending"/> — log criado, ainda não processado pelo worker.</item>
/// <item><see cref="Sent"/> — provider aceitou o envio (com ProviderMessageId).</item>
/// <item><see cref="Failed"/> — falha definitiva (ex: 4xx) ou esgotou retries.</item>
/// </list>
/// </summary>
public enum EmailStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
}
