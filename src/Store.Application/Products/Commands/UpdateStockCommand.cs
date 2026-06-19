using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Inventory;
using Store.Domain.Auditing;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public enum StockAdjustment
{
    Increase,
    Decrease,
}

/// <summary>
/// Ajuste manual de estoque (ADR-044). Protegido contra erro humano:
/// motivo obrigatório, quantidade &gt; 0, nunca deixa estoque negativo,
/// proteção de concorrência (xmin + <see cref="ExpectedCurrentStock"/>) e
/// confirmação reforçada para "saída grande".
/// </summary>
/// <param name="ExpectedCurrentStock">
/// Estoque que o operador viu na tela. Quando informado, o backend rejeita o ajuste
/// se o saldo atual divergir (dado desatualizado) — proteção de UX antes do xmin.
/// </param>
/// <param name="ConfirmLargeDecrease">
/// Confirmação reforçada exigida quando a saída é "grande" (≥ 50% do físico atual
/// ou que zera o estoque).
/// </param>
public sealed record UpdateStockCommand(
    Guid ProductId,
    int Quantity,
    StockAdjustment Adjustment,
    string Reason,
    int? ExpectedCurrentStock = null,
    bool ConfirmLargeDecrease = false) : ICommand;

internal sealed class UpdateStockCommandValidator : AbstractValidator<UpdateStockCommand>
{
    public UpdateStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("Quantidade deve ser maior que zero.");
        RuleFor(x => x.Adjustment).IsInEnum();
        // Ajuste manual de estoque EXIGE motivo (auditoria).
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Informe o motivo do ajuste de estoque.")
            .MaximumLength(500);
        RuleFor(x => x.ExpectedCurrentStock)
            .GreaterThanOrEqualTo(0).When(x => x.ExpectedCurrentStock.HasValue);
    }
}

internal sealed class UpdateStockCommandHandler : ICommandHandler<UpdateStockCommand>
{
    /// <summary>Saída ≥ 50% do físico atual é considerada "grande" (ADR-044).</summary>
    private const decimal LargeDecreaseRatio = 0.5m;

    private readonly IProductRepository _products;
    private readonly IInventoryMovementService _movements;
    private readonly IAdminAuditLogger _audit;
    private readonly IIdempotencyService _idempotency;
    private readonly IIdempotencyContext _idempotencyContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateStockCommand> _validator;

    public UpdateStockCommandHandler(
        IProductRepository products,
        IInventoryMovementService movements,
        IAdminAuditLogger audit,
        IIdempotencyService idempotency,
        IIdempotencyContext idempotencyContext,
        IUnitOfWork unitOfWork,
        IValidator<UpdateStockCommand> validator)
    {
        _products = products;
        _movements = movements;
        _audit = audit;
        _idempotency = idempotency;
        _idempotencyContext = idempotencyContext;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateStockCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // IDEMPOTÊNCIA (ADR-044): só quando o cliente envia Idempotency-Key. Duplo clique
        // no Admin reaproveita a mesma key e não aplica o ajuste duas vezes. Sem header,
        // segue o fluxo normal (ajustes idênticos legítimos não são deduplicados).
        var key = _idempotencyContext.Key;
        if (key is null)
        {
            await ApplyAsync(command, cancellationToken);
            return;
        }

        var requestHash = IdempotencyHash.Of(
            command.ProductId, command.Quantity, command.Adjustment, command.Reason);
        var begin = await _idempotency.BeginAsync(
            IdempotencyScopes.StockAdjust, key, requestHash, cancellationToken);
        if (begin.Outcome == IdempotencyOutcome.AlreadyCompleted)
            return; // ajuste já aplicado anteriormente — no-op idempotente.
        if (begin.Outcome == IdempotencyOutcome.InProgress)
            throw new IdempotencyInProgressException();

        try
        {
            await ApplyAsync(command, cancellationToken);
            await _idempotency.CompleteAsync(
                IdempotencyScopes.StockAdjust, key, "Product", command.ProductId, cancellationToken);
        }
        catch
        {
            await _idempotency.FailAsync(IdempotencyScopes.StockAdjust, key, cancellationToken);
            throw;
        }
    }

    private async Task ApplyAsync(UpdateStockCommand command, CancellationToken cancellationToken)
    {
        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        var physicalBefore = product.Stock;

        // Proteção contra dado desatualizado (ADR-044): o que o operador viu precisa
        // bater com o saldo atual. O xmin é a defesa final no SaveChanges (concorrência
        // real); esta checagem dá uma mensagem clara mais cedo.
        if (command.ExpectedCurrentStock is { } expected && expected != physicalBefore)
        {
            throw new BusinessRuleException(
                "O estoque deste produto foi alterado por outra operação. Atualize a página e tente novamente.",
                BusinessRuleCodes.StockConflict);
        }

        if (command.Adjustment == StockAdjustment.Increase)
        {
            product.IncreaseStock(command.Quantity);
        }
        else
        {
            EnsureLargeDecreaseConfirmed(command, physicalBefore);
            // DecreaseStock já impede estoque negativo (InsufficientStockException).
            product.DecreaseStock(command.Quantity);
        }

        _products.Update(product);

        await _movements.RecordManualAdjustmentAsync(
            product, physicalBefore, product.Stock, command.Reason, cancellationToken);

        await _audit.LogAsync(
            AdminAuditAction.ProductStockAdjusted,
            AuditedEntityType.Product,
            product.Id.ToString(),
            product.Name,
            $"Estoque de \"{product.Name}\" ajustado de {physicalBefore} para {product.Stock}. Motivo: {command.Reason}.",
            before: new { Stock = physicalBefore },
            after: new { product.Stock },
            metadata: new { command.Reason, command.Adjustment, command.Quantity },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Saída "grande" (≥ 50% do físico atual ou que zera o estoque) exige confirmação
    /// reforçada explícita do operador (ADR-044). Não se aplica a estoque já zerado.
    /// </summary>
    private static void EnsureLargeDecreaseConfirmed(UpdateStockCommand command, int physicalBefore)
    {
        if (command.ConfirmLargeDecrease || physicalBefore <= 0) return;

        var resultsInZero = command.Quantity >= physicalBefore;
        var isLargeRatio = command.Quantity >= Math.Ceiling(physicalBefore * LargeDecreaseRatio);
        if (resultsInZero || isLargeRatio)
        {
            throw new BusinessRuleException(
                "Esta é uma saída grande de estoque. Confirme a operação para prosseguir.",
                BusinessRuleCodes.StockLargeDecreaseConfirmation);
        }
    }
}
