using FluentValidation;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Promotions.Dtos;
using Store.Domain.Auditing;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Commands;

/// <summary>Faz upload (otimizado p/ WebP) da imagem de um banner e grava URL/key.</summary>
public sealed record UploadBannerImageCommand(
    Guid BannerId,
    Stream Content,
    string FileName,
    string ContentType) : ICommand<BannerDto>;

internal sealed class UploadBannerImageCommandValidator : AbstractValidator<UploadBannerImageCommand>
{
    private static readonly string[] AllowedContentTypes =
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp",
    };

    public UploadBannerImageCommandValidator(IOptions<StorageUploadOptions> options)
    {
        var maxBytes = options.Value.MaxUploadSizeBytes;
        RuleFor(x => x.Content).NotNull();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .Must(ct => AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Tipo de imagem não suportado. Use JPEG, PNG ou WebP.");
        RuleFor(x => x.Content)
            .Must(s => !s.CanSeek || s.Length > 0).WithMessage("Arquivo vazio.")
            .Must(s => !s.CanSeek || s.Length <= maxBytes)
            .WithMessage($"Imagem excede o limite de {options.Value.MaxUploadSizeMb} MB.");
    }
}

internal sealed class UploadBannerImageCommandHandler : ICommandHandler<UploadBannerImageCommand, BannerDto>
{
    private readonly IPromotionRepository _promotions;
    private readonly IFileStorageProvider _storage;
    private readonly IImageProcessor _imageProcessor;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UploadBannerImageCommand> _validator;

    public UploadBannerImageCommandHandler(
        IPromotionRepository promotions,
        IFileStorageProvider storage,
        IImageProcessor imageProcessor,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<UploadBannerImageCommand> validator)
    {
        _promotions = promotions;
        _storage = storage;
        _imageProcessor = imageProcessor;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<BannerDto> HandleAsync(UploadBannerImageCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var banner = await _promotions.GetBannerAsync(command.BannerId, cancellationToken)
            ?? throw new NotFoundException(nameof(StorefrontBanner), command.BannerId);

        var now = _clock.UtcNow;
        var storageKey = StorageKeys.PromotionBanner(banner.Id);

        using var processed = await _imageProcessor.ProcessAsync(command.Content, cancellationToken);
        var result = await _storage.UploadAsync(
            new FileStorageUpload(processed.Original, storageKey, processed.ContentType), cancellationToken);

        // Key fixa por banner → versiona a URL pública para cache busting.
        banner.SetImage($"{result.PublicUrl}?v={now.Ticks}", storageKey, now);

        await _audit.LogAsync(
            AdminAuditAction.PromotionUpdated,
            AuditedEntityType.Promotion,
            banner.Id.ToString(),
            banner.Title,
            $"Imagem do banner \"{banner.Title}\" atualizada.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return PromotionMapping.ToDto(banner);
    }
}
