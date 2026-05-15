using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public sealed record UploadProductImageCommand(
    Guid ProductId,
    Stream Content,
    string FileName,
    string ContentType) : ICommand<Uri>;

internal sealed class UploadProductImageCommandValidator : AbstractValidator<UploadProductImageCommand>
{
    private static readonly string[] AllowedContentTypes =
    {
        "image/jpeg",
        "image/png",
        "image/webp",
    };

    public UploadProductImageCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Content).NotNull();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .Must(ct => AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Tipo de imagem não suportado. Use JPEG, PNG ou WebP.");
    }
}

internal sealed class UploadProductImageCommandHandler : ICommandHandler<UploadProductImageCommand, Uri>
{
    private readonly IProductRepository _products;
    private readonly IFileStorageService _storage;
    private readonly IValidator<UploadProductImageCommand> _validator;

    public UploadProductImageCommandHandler(
        IProductRepository products,
        IFileStorageService storage,
        IValidator<UploadProductImageCommand> validator)
    {
        _products = products;
        _storage = storage;
        _validator = validator;
    }

    public async Task<Uri> HandleAsync(UploadProductImageCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        _ = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        return await _storage.UploadAsync(command.Content, command.FileName, command.ContentType, cancellationToken);
    }
}
