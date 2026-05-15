using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Payments.Dtos;
using Store.Domain.Payments;

namespace Store.Application.Payments.Queries;

public sealed record GetPaymentByIdQuery(Guid PaymentId) : IQuery<PaymentDto>;

internal sealed class GetPaymentByIdQueryHandler : IQueryHandler<GetPaymentByIdQuery, PaymentDto>
{
    private readonly IPaymentRepository _payments;

    public GetPaymentByIdQueryHandler(IPaymentRepository payments)
    {
        _payments = payments;
    }

    public async Task<PaymentDto> HandleAsync(GetPaymentByIdQuery query, CancellationToken cancellationToken)
    {
        var payment = await _payments.GetByIdAsync(query.PaymentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Payment), query.PaymentId);

        return payment.Adapt<PaymentDto>();
    }
}
