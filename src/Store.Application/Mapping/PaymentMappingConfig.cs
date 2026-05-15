using Mapster;
using Store.Application.Payments.Dtos;
using Store.Domain.Payments;

namespace Store.Application.Mapping;

public sealed class PaymentMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Payment, PaymentDto>()
            .Map(dest => dest.Amount, src => src.Amount.ToDto())
            .Map(dest => dest.CreatedAt, src => new DateTimeOffset(
                DateTime.SpecifyKind(src.CreatedAt, DateTimeKind.Utc)))
            .Map(dest => dest.ProcessedAt, src => src.ProcessedAt == null
                ? (DateTimeOffset?)null
                : new DateTimeOffset(DateTime.SpecifyKind(src.ProcessedAt.Value, DateTimeKind.Utc)));
    }
}
