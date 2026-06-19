using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Carts.Dtos;
using Store.Application.Carts.Recovery.Dtos;
using Store.Domain.Carts;

namespace Store.Application.Carts.Recovery.Commands;

/// <summary>
/// Resolve um link de recuperação de carrinho a partir do token (plaintext).
/// Marca o clique quando válido e devolve o carrinho para o storefront restaurar.
/// É um comando (e não query) por ter efeito colateral: registrar o clique.
/// </summary>
public sealed record RecoverCartCommand(string Token) : ICommand<RecoverCartResultDto>;

internal sealed class RecoverCartCommandHandler : ICommandHandler<RecoverCartCommand, RecoverCartResultDto>
{
    private readonly IAbandonedCartRecoveryRepository _recoveries;
    private readonly ICartRepository _carts;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public RecoverCartCommandHandler(
        IAbandonedCartRecoveryRepository recoveries,
        ICartRepository carts,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _recoveries = recoveries;
        _carts = carts;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<RecoverCartResultDto> HandleAsync(RecoverCartCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Token))
            return RecoverCartResultDto.Invalid;

        var hash = AbandonedCartRecovery.HashToken(command.Token);
        var recovery = await _recoveries.GetByTokenHashAsync(hash, cancellationToken);
        if (recovery is null)
            return RecoverCartResultDto.Invalid;

        var now = _clock.UtcNow;
        if (recovery.IsExpired(now))
        {
            recovery.MarkExpired(now);
            _recoveries.Update(recovery);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return RecoverCartResultDto.Expired;
        }

        var cart = await _carts.GetByIdAsync(recovery.CartId, cancellationToken);
        if (cart is null)
            return RecoverCartResultDto.Invalid;

        recovery.MarkClicked(now);
        _recoveries.Update(recovery);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return RecoverCartResultDto.Valid(cart.Adapt<CartDto>());
    }
}
