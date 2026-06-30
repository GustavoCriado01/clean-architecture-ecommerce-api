namespace Store.Domain.Promotions;

/// <summary>Onde um banner da vitrine aparece no storefront.</summary>
public enum BannerPlacement
{
    /// <summary>Carrossel principal da home.</summary>
    Hero = 1,
    /// <summary>Faixas promocionais (3 cartões) abaixo do hero.</summary>
    PromoStrip = 2,
    /// <summary>Modal de promoção exibido após alguns segundos na loja.</summary>
    Modal = 3,
}
