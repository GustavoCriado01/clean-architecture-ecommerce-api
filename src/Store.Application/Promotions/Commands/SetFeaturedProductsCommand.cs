using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Auditing;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Commands;

/// <summary>
/// Define (substitui) a curadoria de uma seção da home com uma lista ORDENADA de
/// produtos. Lista vazia limpa a seção (volta ao automático). Produtos inexistentes,
/// inativos ou removidos são rejeitados.
/// </summary>
public sealed record SetFeaturedProductsCommand(
    FeaturedSection Section,
    IReadOnlyList<Guid> ProductIds) : ICommand;

internal sealed class SetFeaturedProductsCommandValidator : AbstractValidator<SetFeaturedProductsCommand>
{
    public SetFeaturedProductsCommandValidator()
    {
        RuleFor(x => x.Section).IsInEnum();
        RuleFor(x => x.ProductIds).NotNull();
        RuleFor(x => x.ProductIds.Count).LessThanOrEqualTo(24)
            .WithMessage("No máximo 24 produtos por seção.");
        RuleForEach(x => x.ProductIds).NotEmpty();
    }
}

internal sealed class SetFeaturedProductsCommandHandler : ICommandHandler<SetFeaturedProductsCommand>
{
    private readonly IPromotionRepository _promotions;
    private readonly IProductRepository _products;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<SetFeaturedProductsCommand> _validator;

    public SetFeaturedProductsCommandHandler(
        IPromotionRepository promotions,
        IProductRepository products,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<SetFeaturedProductsCommand> validator)
    {
        _promotions = promotions;
        _products = products;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task HandleAsync(SetFeaturedProductsCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var distinctIds = command.ProductIds.Distinct().ToList();
        if (distinctIds.Count > 0)
        {
            var found = await _products.GetByIdsAsync(distinctIds, cancellationToken);
            var validIds = found
                .Where(p => p.IsActive && !p.IsDeleted)
                .Select(p => p.Id)
                .ToHashSet();
            var invalid = distinctIds.Where(id => !validIds.Contains(id)).ToList();
            if (invalid.Count > 0)
                throw new ValidationException("Há produtos inválidos, inativos ou removidos na seleção.");
        }

        var now = _clock.UtcNow;

        // Reconcilia (em vez de recriar) para não violar o índice único (Section,
        // ProductId) quando um produto permanece na seleção: mantém os que ficam
        // (reordenando), remove os que saíram e adiciona os novos.
        var existing = await _promotions.ListFeaturedBySectionAsync(command.Section, cancellationToken);
        var byProduct = existing.ToDictionary(f => f.ProductId);
        var newIds = distinctIds.ToHashSet();

        _promotions.RemoveFeatured(existing.Where(f => !newIds.Contains(f.ProductId)).ToList());

        for (var i = 0; i < distinctIds.Count; i++)
        {
            var productId = distinctIds[i];
            if (byProduct.TryGetValue(productId, out var current))
                current.Reorder(i);
            else
                _promotions.AddFeatured(new FeaturedProduct(command.Section, productId, i, now));
        }

        await _audit.LogAsync(
            AdminAuditAction.FeaturedProductsUpdated,
            AuditedEntityType.Promotion,
            command.Section.ToString(),
            $"Seção {command.Section}",
            $"Curadoria da seção {command.Section} atualizada ({distinctIds.Count} produto(s)).",
            after: new { command.Section, Count = distinctIds.Count },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
