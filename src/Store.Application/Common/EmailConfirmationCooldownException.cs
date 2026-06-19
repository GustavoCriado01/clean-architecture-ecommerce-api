namespace Store.Application.Common;

/// <summary>
/// Lançada quando um reenvio de código de confirmação é solicitado dentro da
/// janela de cooldown (1 reenvio a cada 2 minutos). A API mapeia para 429 com
/// <c>retryAfterSeconds</c>, para o frontend exibir a contagem regressiva.
/// </summary>
public sealed class EmailConfirmationCooldownException : Exception
{
    public int RetryAfterSeconds { get; }

    public EmailConfirmationCooldownException(TimeSpan retryAfter)
        : base("Aguarde alguns instantes antes de solicitar um novo código.")
    {
        RetryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
    }
}
