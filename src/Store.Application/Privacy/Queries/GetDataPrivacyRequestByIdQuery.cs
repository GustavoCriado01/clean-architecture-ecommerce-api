using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Privacy.Dtos;
using Store.Domain.Privacy;

namespace Store.Application.Privacy.Queries;

public sealed record GetDataPrivacyRequestByIdQuery(Guid Id) : IQuery<DataPrivacyRequestDto>;

internal sealed class GetDataPrivacyRequestByIdQueryHandler
    : IQueryHandler<GetDataPrivacyRequestByIdQuery, DataPrivacyRequestDto>
{
    private readonly IDataPrivacyRequestRepository _requests;
    private readonly ICustomerRepository _customers;

    public GetDataPrivacyRequestByIdQueryHandler(
        IDataPrivacyRequestRepository requests, ICustomerRepository customers)
    {
        _requests = requests;
        _customers = customers;
    }

    public async Task<DataPrivacyRequestDto> HandleAsync(
        GetDataPrivacyRequestByIdQuery query, CancellationToken cancellationToken)
    {
        var request = await _requests.GetByIdAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(DataPrivacyRequest), query.Id);

        var customer = await _customers.GetByIdAsync(request.CustomerId, cancellationToken);
        return request.ToDto(customer?.IsAnonymized);
    }
}
