using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Auditing;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Commands;

public sealed record CreateBannerCommand(
    BannerPlacement Placement,
    string Title,
    string? Subtitle = null,
    string? CtaLabel = null,
    string? CtaUrl = null,
    int SortOrder = 0,
    bool IsEnabled = true,
    DateTime? StartsAt = null,
    DateTime? EndsAt = null,
    int? ModalDelaySeconds = null) : ICommand<Guid>;

internal sealed class CreateBannerCommandValidator : AbstractValidator<CreateBannerCommand>
{
    public CreateBannerCommandValidator()
    {
        RuleFor(x => x.Placement).IsInEnum();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Subtitle).MaximumLength(300);
        RuleFor(x => x.CtaLabel).MaximumLength(60);
        RuleFor(x => x.CtaUrl).MaximumLength(2048);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ModalDelaySeconds).InclusiveBetween(0, 600).When(x => x.ModalDelaySeconds is not null);
    }
}

internal sealed class CreateBannerCommandHandler : ICommandHandler<CreateBannerCommand, Guid>
{
    private readonly IPromotionRepository _promotions;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<CreateBannerCommand> _validator;

    public CreateBannerCommandHandler(
        IPromotionRepository promotions,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<CreateBannerCommand> validator)
    {
        _promotions = promotions;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateBannerCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var banner = new StorefrontBanner(
            command.Placement,
            command.Title,
            command.Subtitle,
            command.CtaLabel,
            command.CtaUrl,
            command.SortOrder,
            command.IsEnabled,
            command.StartsAt,
            command.EndsAt,
            command.ModalDelaySeconds,
            _clock.UtcNow);
        _promotions.AddBanner(banner);

        await _audit.LogAsync(
            AdminAuditAction.PromotionCreated,
            AuditedEntityType.Promotion,
            banner.Id.ToString(),
            banner.Title,
            $"Banner \"{banner.Title}\" ({banner.Placement}) criado.",
            after: new { command.Placement, command.Title, command.IsEnabled },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return banner.Id;
    }
}
