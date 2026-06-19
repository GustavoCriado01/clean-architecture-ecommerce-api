namespace Store.Application.Wishlist.Dtos;

/// <summary>Resultado do toggle de favorito: estado final do item.</summary>
public sealed record WishlistToggleResultDto(bool IsFavorite);
