using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Promotions.Dtos;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Queries;

/// <summary>Todos os banners (admin), em qualquer estado.</summary>
public sealed record ListBannersQuery : IQuery<IReadOnlyList<BannerDto>>;

internal sealed class ListBannersQueryHandler : IQueryHandler<ListBannersQuery, IReadOnlyList<BannerDto>>
{
    private readonly IPromotionRepository _promotions;

    public ListBannersQueryHandler(IPromotionRepository promotions) => _promotions = promotions;

    public async Task<IReadOnlyList<BannerDto>> HandleAsync(ListBannersQuery query, CancellationToken cancellationToken)
    {
        var banners = await _promotions.ListBannersAsync(cancellationToken);
        return banners.Select(PromotionMapping.ToDto).ToList();
    }
}

public sealed record GetBannerByIdQuery(Guid Id) : IQuery<BannerDto>;

internal sealed class GetBannerByIdQueryHandler : IQueryHandler<GetBannerByIdQuery, BannerDto>
{
    private readonly IPromotionRepository _promotions;

    public GetBannerByIdQueryHandler(IPromotionRepository promotions) => _promotions = promotions;

    public async Task<BannerDto> HandleAsync(GetBannerByIdQuery query, CancellationToken cancellationToken)
    {
        var banner = await _promotions.GetBannerAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(StorefrontBanner), query.Id);
        return PromotionMapping.ToDto(banner);
    }
}
