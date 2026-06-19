using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Application.Privacy;

internal sealed class CustomerAnonymizationService : ICustomerAnonymizationService
{
    private readonly ICustomerRepository _customers;
    private readonly ICartRepository _carts;
    private readonly IWishlistRepository _wishlist;
    private readonly IAbandonedCartRecoveryRepository _recoveries;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<CustomerAnonymizationService> _logger;

    public CustomerAnonymizationService(
        ICustomerRepository customers,
        ICartRepository carts,
        IWishlistRepository wishlist,
        IAbandonedCartRecoveryRepository recoveries,
        IDateTimeProvider clock,
        ILogger<CustomerAnonymizationService> logger)
    {
        _customers = customers;
        _carts = carts;
        _wishlist = wishlist;
        _recoveries = recoveries;
        _clock = clock;
        _logger = logger;
    }

    public async Task AnonymizeAsync(Guid customerId, string? reason, CancellationToken cancellationToken)
    {
        var customer = await _customers.GetByIdAsync(customerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), customerId);

        // IDEMPOTÊNCIA (ADR-045): se já anonimizado, não reescreve nada nem mexe em
        // carrinho/wishlist (já limpos). Sair cedo evita trocar o e-mail anônimo de novo.
        if (customer.IsAnonymized)
        {
            _logger.LogInformation("Cliente {CustomerId} já estava anonimizado — no-op.", customerId);
            return;
        }

        var now = _clock.UtcNow;

        // 1) Mascarra dados pessoais, revoga marketing, invalida tokens/senha,
        //    remove endereços (owned). Bloqueia login via CanLogin derivado.
        customer.Anonymize(reason, now);
        _customers.Update(customer);

        // 2) Carrinho ativo → esvaziado; recuperação de carrinho ativa → encerrada.
        var cart = await _carts.GetByCustomerIdAsync(customerId, cancellationToken);
        if (cart is not null)
        {
            var recovery = await _recoveries.GetActiveByCartIdAsync(cart.Id, cancellationToken);
            if (recovery is not null)
            {
                recovery.MarkExpired(now);
                _recoveries.Update(recovery);
            }

            cart.Clear();
            cart.Touch(now);
            _carts.Update(cart);
        }

        // 3) Wishlist removida (bulk).
        await _wishlist.RemoveAllForCustomerAsync(customerId, cancellationToken);

        _logger.LogInformation("Cliente {CustomerId} anonimizado (LGPD).", customerId);
    }
}
