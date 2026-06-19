namespace Store.Application.Auth.Dtos;

/// <summary>
/// Returned by RegisterCommand after a successful signup. The API layer no
/// longer emits a JWT here — the user has to confirm the e-mail (via a code
/// sent by e-mail) and then log in. The DTO carries enough info for the
/// frontend to route to the confirmation page.
/// </summary>
public sealed record RegisterResultDto(
    Guid UserId,
    string Email,
    bool EmailConfirmationRequired);
