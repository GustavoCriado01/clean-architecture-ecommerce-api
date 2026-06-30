using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Promotions.Dtos;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Queries;

/// <summary>Banners ativos agora, agrupados por posição, para a home pública.</summary>
public sealed record GetPublicPromotionsQuery : IQuery<PublicPromotionsDto>;

internal sealed class GetPublicPromotionsQueryHandler
    : IQueryHandler<GetPublicPromotionsQuery, PublicPromotionsDto>
{
    private readonly IPromotionRepository _promotions;
    private readonly IDateTimeProvider _clock;

    public GetPublicPromotionsQueryHandler(IPromotionRepository promotions, IDateTimeProvider clock)
    {
        _promotions = promotions;
        _clock = clock;
    }

    public async Task<PublicPromotionsDto> HandleAsync(GetPublicPromotionsQuery query, CancellationToken cancellationToken)
    {
        var active = await _promotions.ListActiveBannersAsync(_clock.UtcNow, cancellationToken);

        var hero = active
            .Where(b => b.Placement == BannerPlacement.Hero)
            .Select(PromotionMapping.ToPublicDto)
            .ToList();

        var strip = active
            .Where(b => b.Placement == BannerPlacement.PromoStrip)
            .Select(PromotionMapping.ToPublicDto)
            .ToList();

        // Apenas um modal por vez (o de menor ordem).
        var modal = active
            .Where(b => b.Placement == BannerPlacement.Modal)
            .Select(PromotionMapping.ToPublicDto)
            .FirstOrDefault();

        return new PublicPromotionsDto(hero, strip, modal);
    }
}
