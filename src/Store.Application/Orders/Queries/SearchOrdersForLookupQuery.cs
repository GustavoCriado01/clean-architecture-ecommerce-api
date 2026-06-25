using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Orders.Dtos;

namespace Store.Application.Orders.Queries;

/// <summary>
/// Autocomplete de pedidos para telas administrativas (ex.: associar nota
/// fiscal). Casa o termo com número do pedido, nome ou e-mail do cliente.
/// </summary>
public sealed record SearchOrdersForLookupQuery(string? Term, int Limit = 10)
    : IQuery<IReadOnlyList<OrderLookupDto>>;

internal sealed class SearchOrdersForLookupQueryHandler
    : IQueryHandler<SearchOrdersForLookupQuery, IReadOnlyList<OrderLookupDto>>
{
    private readonly IOrderRepository _orders;

    public SearchOrdersForLookupQueryHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<IReadOnlyList<OrderLookupDto>> HandleAsync(
        SearchOrdersForLookupQuery query,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(query.Limit, 1, 25);
        var items = await _orders.SearchForLookupAsync(query.Term, limit, cancellationToken);

        return items
            .Select(i => new OrderLookupDto(
                i.Id, i.OrderNumber, i.CustomerName, i.CustomerEmail, i.Status, i.CreatedAt))
            .ToList();
    }
}
