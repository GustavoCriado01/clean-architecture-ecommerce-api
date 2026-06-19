namespace Store.Application.Common;

/// <summary>
/// Thrown by LoginCommand when a customer tries to log in before confirming
/// their e-mail. The API layer maps this to a 403 with a distinct
/// <c>email_not_confirmed</c> code so the frontend can redirect to the
/// confirmation flow.
/// </summary>
public sealed class EmailNotConfirmedException : Exception
{
    public EmailNotConfirmedException()
        : base("Confirme seu e-mail antes de entrar.") { }
}
