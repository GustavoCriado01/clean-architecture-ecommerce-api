using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Coupons;
using Store.Domain.Newsletter;

namespace Store.Application.Newsletter;

/// <summary>Resultado da inscrição: e-mail, cupom de boas-vindas e se já era inscrito.</summary>
public sealed record NewsletterSubscriptionDto(
    string Email,
    string? CouponCode,
    int DiscountPercent,
    bool AlreadySubscribed);

public sealed record SubscribeNewsletterCommand(
    string Email,
    string? Source = "storefront") : ICommand<NewsletterSubscriptionDto>;

internal sealed class SubscribeNewsletterCommandValidator : AbstractValidator<SubscribeNewsletterCommand>
{
    public SubscribeNewsletterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.Source).MaximumLength(50);
    }
}

internal sealed class SubscribeNewsletterCommandHandler
    : ICommandHandler<SubscribeNewsletterCommand, NewsletterSubscriptionDto>
{
    private const int WelcomeDiscountPercent = 10;
    private const int WelcomeValidityDays = 30;

    private readonly INewsletterRepository _newsletter;
    private readonly ICouponRepository _coupons;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<SubscribeNewsletterCommand> _validator;

    public SubscribeNewsletterCommandHandler(
        INewsletterRepository newsletter,
        ICouponRepository coupons,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<SubscribeNewsletterCommand> validator)
    {
        _newsletter = newsletter;
        _coupons = coupons;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<NewsletterSubscriptionDto> HandleAsync(
        SubscribeNewsletterCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var email = command.Email.Trim().ToLowerInvariant();

        // Idempotente: reinscrição devolve o mesmo cupom, sem duplicar.
        var existing = await _newsletter.GetByEmailAsync(email, cancellationToken);
        if (existing is not null)
            return new NewsletterSubscriptionDto(
                existing.Email, existing.WelcomeCouponCode, WelcomeDiscountPercent, AlreadySubscribed: true);

        var now = _clock.UtcNow;
        var code = await GenerateUniqueCodeAsync(cancellationToken);

        var coupon = new Coupon(
            code,
            CouponType.Percentage,
            WelcomeDiscountPercent,
            minOrderAmount: null,
            expiresAt: now.AddDays(WelcomeValidityDays),
            maxUses: 1,
            description: "Cupom de boas-vindas (newsletter)",
            startsAt: now);
        _coupons.Add(coupon);

        var subscriber = new NewsletterSubscriber(email, command.Source, code, now);
        _newsletter.Add(subscriber);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new NewsletterSubscriptionDto(email, code, WelcomeDiscountPercent, AlreadySubscribed: false);
    }

    private async Task<string> GenerateUniqueCodeAsync(CancellationToken cancellationToken)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // sem caracteres ambíguos
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var suffix = new string(Enumerable.Range(0, 4)
                .Select(_ => alphabet[Random.Shared.Next(alphabet.Length)]).ToArray());
            var code = $"BEMVINDO{suffix}";
            if (!await _coupons.ExistsByCodeAsync(code, cancellationToken))
                return code;
        }
        // Fallback praticamente impossível de colidir.
        return $"BEMVINDO{Guid.NewGuid():N}"[..16].ToUpperInvariant();
    }
}
