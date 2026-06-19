using Store.Domain.Operations;

namespace Store.Application.Operations;

/// <summary>
/// Ponto único de abertura de <see cref="OrderOperationalIssue"/> (ADR-034). Faz
/// deduplicação: se já existe uma issue ABERTA do mesmo tipo para o pedido, retorna
/// a existente em vez de criar outra. Os métodos apenas encenam (o caller chama
/// SaveChanges), seguindo a convenção dos demais serviços de aplicação.
/// </summary>
public interface IOperationalIssueService
{
    Task<OrderOperationalIssue> RaiseAsync(
        Guid orderId,
        OperationalIssueType type,
        OperationalIssueSeverity severity,
        string description,
        CancellationToken cancellationToken,
        Guid? paymentId = null,
        Guid? shipmentId = null,
        string? metadataJson = null,
        string? correlationId = null);
}
