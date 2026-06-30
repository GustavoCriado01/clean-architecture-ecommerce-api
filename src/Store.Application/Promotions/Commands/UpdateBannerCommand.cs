using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Promotions.Dtos;
using Store.Domain.Auditing;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Commands;

public sealed record UpdateBannerCommand(
    Guid Id,
    string Title,
    string? Subtitle,
    string? CtaLabel,
    string? CtaUrl,
    int SortOrder,
    bool IsEnabled,
    DateTime? StartsAt,
    DateTime? EndsAt,
    int? ModalDelaySeconds) : ICommand<BannerDto>;

internal sealed class UpdateBannerCommandValidator : AbstractValidator<UpdateBannerCommand>
{
    public UpdateBannerCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Subtitle).MaximumLength(300);
        RuleFor(x => x.CtaLabel).MaximumLength(60);
        RuleFor(x => x.CtaUrl).MaximumLength(2048);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ModalDelaySeconds).InclusiveBetween(0, 600).When(x => x.ModalDelaySeconds is not null);
    }
}

internal sealed class UpdateBannerCommandHandler : ICommandHandler<UpdateBannerCommand, BannerDto>
{
    private readonly IPromotionRepository _promotions;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UpdateBannerCommand> _validator;

    public UpdateBannerCommandHandler(
        IPromotionRepository promotions,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<UpdateBannerCommand> validator)
    {
        _promotions = promotions;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<BannerDto> HandleAsync(UpdateBannerCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var banner = await _promotions.GetBannerAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(StorefrontBanner), command.Id);

        banner.Update(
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

        await _audit.LogAsync(
            AdminAuditAction.PromotionUpdated,
            AuditedEntityType.Promotion,
            banner.Id.ToString(),
            banner.Title,
            $"Banner \"{banner.Title}\" ({banner.Placement}) atualizado.",
            after: new { command.Title, command.IsEnabled, command.SortOrder },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return PromotionMapping.ToDto(banner);
    }
}
