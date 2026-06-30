using Store.Application.Promotions.Dtos;
using Store.Domain.Promotions;

namespace Store.Application.Promotions;

internal static class PromotionMapping
{
    public static BannerDto ToDto(StorefrontBanner b) => new(
        b.Id, b.Placement, b.Title, b.Subtitle, b.CtaLabel, b.CtaUrl,
        b.ImageUrl, b.SortOrder, b.IsEnabled, b.StartsAt, b.EndsAt,
        b.ModalDelaySeconds, b.CreatedAt, b.UpdatedAt);

    public static PublicBannerDto ToPublicDto(StorefrontBanner b) => new(
        b.Id, b.Placement, b.Title, b.Subtitle, b.CtaLabel, b.CtaUrl,
        b.ImageUrl, b.ModalDelaySeconds);
}
