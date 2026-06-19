using FluentValidation;
using Mapster;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Products.Dtos;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public sealed record AddProductImageCommand(
    Guid ProductId,
    Stream Content,
    string FileName,
    string ContentType,
    string? AltText = null) : ICommand<ProductImageDto>;

internal sealed class AddProductImageCommandValidator : AbstractValidator<AddProductImageCommand>
{
    private static readonly string[] AllowedContentTypes =
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp",
    };

    public AddProductImageCommandValidator(IOptions<StorageUploadOptions> options)
    {
        var maxBytes = options.Value.MaxUploadSizeBytes;

        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Content).NotNull();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .Must(ct => AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Tipo de imagem não suportado. Use JPEG, PNG ou WebP.");
        RuleFor(x => x.Content)
            .Must(stream => !stream.CanSeek || stream.Length > 0)
            .WithMessage("Arquivo vazio.");
        RuleFor(x => x.Content)
            .Must(stream => !stream.CanSeek || stream.Length <= maxBytes)
            .WithMessage($"Imagem excede o limite de {options.Value.MaxUploadSizeMb} MB.");
    }
}

internal sealed class AddProductImageCommandHandler : ICommandHandler<AddProductImageCommand, ProductImageDto>
{
    private readonly IProductRepository _products;
    private readonly IFileStorageProvider _storage;
    private readonly IImageProcessor _imageProcessor;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<AddProductImageCommand> _validator;

    public AddProductImageCommandHandler(
        IProductRepository products,
        IFileStorageProvider storage,
        IImageProcessor imageProcessor,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<AddProductImageCommand> validator)
    {
        _products = products;
        _storage = storage;
        _imageProcessor = imageProcessor;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<ProductImageDto> HandleAsync(AddProductImageCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        var imageId = Guid.NewGuid();
        var originalKey = StorageKeys.ProductImage(product.Id, imageId);
        var thumbKey = StorageKeys.ProductImageThumbnail(product.Id, imageId);

        // Otimiza (WebP + thumb) e envia ao storage ANTES de tocar no domínio.
        using var processed = await _imageProcessor.ProcessAsync(command.Content, cancellationToken);

        var original = await _storage.UploadAsync(
            new FileStorageUpload(processed.Original, originalKey, processed.ContentType), cancellationToken);
        await _storage.UploadAsync(
            new FileStorageUpload(processed.Thumbnail, thumbKey, processed.ContentType), cancellationToken);

        var thumbUrl = _storage.GetPublicUrl(thumbKey);

        var image = product.AddImage(
            imageId: imageId,
            storageKey: original.StorageKey,
            url: original.PublicUrl,
            thumbnailUrl: thumbUrl,
            altText: command.AltText ?? string.Empty,
            contentType: original.ContentType,
            sizeBytes: original.SizeBytes,
            createdAt: _clock.UtcNow);

        _products.Update(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return image.Adapt<ProductImageDto>();
    }
}
