namespace Store.Application.Privacy;

/// <summary>
/// Anonimização básica de cliente (LGPD, ADR-045). Idempotente e transacional:
/// mascarra/remove os dados pessoais do cadastro, revoga marketing, invalida
/// credenciais/tokens, limpa carrinho/wishlist e encerra a recuperação de carrinho.
/// NÃO toca pedidos/snapshots/pagamentos/auditoria. NÃO comita — o chamador é dono
/// da transação (para registrar a solicitação/auditoria no mesmo SaveChanges).
/// </summary>
public interface ICustomerAnonymizationService
{
    Task AnonymizeAsync(Guid customerId, string? reason, CancellationToken cancellationToken);
}
