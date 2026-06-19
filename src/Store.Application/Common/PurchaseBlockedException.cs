namespace Store.Application.Common;

/// <summary>
/// Lançada quando um cliente tenta iniciar o checkout com o e-mail não
/// confirmado há mais de 30 dias. A API mapeia para 403 com o código
/// <c>purchase_blocked</c>, para o frontend exibir a mensagem e as ações de
/// confirmação/reenvio.
/// </summary>
public sealed class PurchaseBlockedException : Exception
{
    public PurchaseBlockedException()
        : base("Seu cadastro está pendente de confirmação há mais de 30 dias. "
            + "Confirme seu e-mail para continuar realizando compras.") { }
}
