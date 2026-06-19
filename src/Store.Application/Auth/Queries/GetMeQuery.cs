using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Auth.Dtos;
using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Application.Auth.Queries;

public sealed record GetMeQuery() : IQuery<AuthenticatedUserDto>;

internal sealed class GetMeQueryHandler : IQueryHandler<GetMeQuery, AuthenticatedUserDto>
{
    private readonly ICurrentUserService _currentUser;
    private readonly ICustomerRepository _customers;
    private readonly IDateTimeProvider _clock;

    public GetMeQueryHandler(ICurrentUserService currentUser, ICustomerRepository customers, IDateTimeProvider clock)
    {
        _currentUser = currentUser;
        _customers = customers;
        _clock = clock;
    }

    public async Task<AuthenticatedUserDto> HandleAsync(GetMeQuery query, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Usuário não autenticado.");

        var customer = await _customers.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), userId);

        return AuthenticatedUserDto.From(customer, _clock.UtcNow);
    }
}
