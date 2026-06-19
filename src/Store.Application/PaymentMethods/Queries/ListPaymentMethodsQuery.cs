using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.PaymentMethods.Dtos;

namespace Store.Application.PaymentMethods.Queries;

/// <summary>
/// Lista os cartões de um cliente. O caller (controller) é responsável por
/// resolver o <c>CustomerId</c> via JWT — anti-IDOR: nunca confiar em
/// <c>?customerId=</c> sem checar role admin.
/// </summary>
public sealed record ListPaymentMethodsQuery(Guid CustomerId) : IQuery<IReadOnlyList<SavedPaymentMethodDto>>;

internal sealed class ListPaymentMethodsQueryValidator : AbstractValidator<ListPaymentMethodsQuery>
{
    public ListPaymentMethodsQueryValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}

internal sealed class ListPaymentMethodsQueryHandler
    : IQueryHandler<ListPaymentMethodsQuery, IReadOnlyList<SavedPaymentMethodDto>>
{
    private readonly ISavedPaymentMethodRepository _repo;
    private readonly IValidator<ListPaymentMethodsQuery> _validator;

    public ListPaymentMethodsQueryHandler(
        ISavedPaymentMethodRepository repo,
        IValidator<ListPaymentMethodsQuery> validator)
    {
        _repo = repo;
        _validator = validator;
    }

    public async Task<IReadOnlyList<SavedPaymentMethodDto>> HandleAsync(
        ListPaymentMethodsQuery query,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var methods = await _repo.ListByCustomerAsync(query.CustomerId, cancellationToken);

        return methods
            .Select(m => new SavedPaymentMethodDto(
                m.Id,
                m.Brand,
                m.CardholderName,
                m.Last4Digits,
                m.ExpirationMonth,
                m.ExpirationYear,
                m.IsDefault,
                m.CreatedAt))
            .ToList();
    }
}
