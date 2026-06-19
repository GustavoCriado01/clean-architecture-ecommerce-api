using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;

namespace Store.Application.Carts.Recovery;

/// <summary>
/// Implementação do motor de recuperação. Mantida na Application para ser
/// orquestrável/testável; o Worker apenas chama <see cref="ProcessAbandonedCartsAsync"/>.
/// </summary>
internal sealed class AbandonedCartRecoveryService : IAbandonedCartRecoveryService
{
    /// <summary>Chave do template semeado em <c>EmailTemplateSeed</c>.</summary>
    public const string TemplateKey = "customer.cart.abandoned";

    private readonly IAbandonedCartQueryService _query;
    private readonly IAbandonedCartRecoveryRepository _repository;
    private readonly IEmailDispatcher _email;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly AbandonedCartOptions _options;
    private readonly ILogger<AbandonedCartRecoveryService> _logger;

    public AbandonedCartRecoveryService(
        IAbandonedCartQueryService query,
        IAbandonedCartRecoveryRepository repository,
        IEmailDispatcher email,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<AbandonedCartOptions> options,
        ILogger<AbandonedCartRecoveryService> logger)
    {
        _query = query;
        _repository = repository;
        _email = email;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AbandonedCartRunSummary> ProcessAbandonedCartsAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug("Recuperação de carrinho desabilitada (Jobs:AbandonedCart:Enabled=false).");
            return AbandonedCartRunSummary.Empty;
        }

        var now = _clock.UtcNow;
        var cutoff = now - _options.AbandonedAfter;
        var eligible = await _query.GetEligibleAsync(cutoff, _options.BatchSize, cancellationToken);
        if (eligible.Count == 0)
            return AbandonedCartRunSummary.Empty;

        var sent = 0;
        var failed = 0;

        foreach (var cart in eligible)
        {
            Domain.Carts.AbandonedCartRecovery recovery;
            string token;
            try
            {
                (recovery, token) = Domain.Carts.AbandonedCartRecovery.Create(
                    cart.CartId, cart.CustomerId, cart.Email, now, _options.TokenLifetime);
                _repository.Add(recovery);
                // O índice único em CartId é a barreira definitiva contra duplicidade
                // em execuções concorrentes; o read-model já exclui carrinhos com
                // recuperação. Se ainda assim colidir, interrompemos a passada (o
                // contexto pode estar inconsistente) — a próxima execução continua.
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Recuperação não criada para o carrinho {CartId} (provável duplicidade). Encerrando a passada.",
                    cart.CartId);
                break;
            }

            try
            {
                var model = BuildModel(cart, token);
                await _email.EnqueueAsync(TemplateKey, cart.Email, model, recovery.Id.ToString(), cancellationToken);
                recovery.MarkSent(now);
                sent++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Falha ao enfileirar e-mail de recuperação do carrinho {CartId}.", cart.CartId);
                recovery.MarkFailed(ex.Message, now);
                failed++;
            }

            _repository.Update(recovery);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation(
            "Recuperação de carrinho: {Eligible} elegíveis, {Sent} enfileirados, {Failed} com falha.",
            eligible.Count, sent, failed);

        return new AbandonedCartRunSummary(eligible.Count, sent, failed);
    }

    public async Task MarkRecoveredForCartAsync(Guid cartId, Guid orderId, CancellationToken cancellationToken)
    {
        var recovery = await _repository.GetActiveByCartIdAsync(cartId, cancellationToken);
        if (recovery is null) return;

        recovery.MarkRecovered(orderId, _clock.UtcNow);
        _repository.Update(recovery);
        // Sem SaveChanges aqui: participa da transação de criação do pedido.
    }

    private static Dictionary<string, string> BuildModel(EligibleAbandonedCart cart, string token)
    {
        var subtotal = CartEmailHtml.Subtotal(cart.Items);
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["customerName"] = cart.CustomerName,
            // O template monta o link como {{websiteUrl}}/cart/recover?token={recoveryToken}.
            // O token é URL-safe (base64url); o composer escapa o placeholder.
            ["recoveryToken"] = token,
            ["itemCount"] = cart.Items.Sum(i => i.Quantity).ToString(),
            ["subtotal"] = subtotal.ToString("F2"),
            ["itemsHtml"] = CartEmailHtml.ItemsTableHtml(cart.Items),
            ["itemsText"] = CartEmailHtml.ItemsText(cart.Items),
        };
    }
}
