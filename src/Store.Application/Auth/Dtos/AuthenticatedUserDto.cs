using Store.Domain.Customers;

namespace Store.Application.Auth.Dtos;

/// <summary>
/// Returned by Register/Login/Me/Confirm. Carries identity info that the API
/// layer uses to mint a JWT, plus the e-mail-confirmation state the frontend
/// needs to drive the banner and the purchase block. No password material
/// crosses this boundary.
/// </summary>
public sealed record AuthenticatedUserDto(
    Guid UserId,
    string Name,
    string Email,
    string Role,
    bool EmailConfirmed,
    bool PurchaseBlocked)
{
    /// <summary>
    /// Projeta o estado de confirmação no instante <paramref name="now"/>:
    /// <see cref="PurchaseBlocked"/> = não confirmado há mais de 30 dias.
    /// </summary>
    public static AuthenticatedUserDto From(Customer customer, DateTime now) =>
        new(
            customer.Id,
            customer.Name,
            customer.Email.Value,
            customer.Role,
            customer.IsEmailConfirmed,
            customer.IsPurchaseBlocked(now));
}
