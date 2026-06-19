using FluentValidation;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Observability;
using Store.Application.Operations;
using Store.Application.Payments.Services;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Payments.Commands;

/// <summary>
/// Cria um pagamento para um pedido. Para <c>CreditCard</c>, aceita dois
/// fluxos opcionais (ADR-020):
/// <list type="bullet">
///   <item><c>SavedPaymentMethodId + Cvv</c> — reusa um cartão salvo (alias).</item>
///   <item><c>CardData + Cvv + SaveCard</c> — 1ª compra com cartão. PAN e CVV
///   passam apenas pelo vault e saem de escopo. Se <c>SaveCard</c>, alias é persistido.</item>
/// </list>
/// Para Pix/Boleto/PayPal/PicPay, o pagamento é criado em <c>Pending</c> — não há
/// integração com vault.
/// </summary>
public sealed record CreatePaymentCommand(
    Guid OrderId,
    string Method,
    Guid? SavedPaymentMethodId = null,
    string? Cvv = null,
    CreditCardData? CardData = null,
    bool SaveCard = false) : ICommand<Guid>;

public sealed record CreditCardData(
    string CardholderName,
    string CardNumber,
    int ExpirationMonth,
    int ExpirationYear);

/// <summary>Contexto seguro do cartão para cobrança + snapshot (sem PAN/CVV).</summary>
internal sealed record CardChargeContext(string AliasToken, string? Brand, string? Last4);

internal sealed class CreatePaymentCommandValidator : AbstractValidator<CreatePaymentCommand>
{
    public CreatePaymentCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Method)
            .NotEmpty()
            .Must(PaymentMethodCatalog.IsValid)
            .WithMessage(
                "Forma de pagamento inválida. Use Pix, Boleto, CreditCard, PayPal ou PicPay.");

        // Quando CreditCard, exige um dos dois caminhos + CVV.
        When(IsCreditCard, () =>
        {
            RuleFor(x => x).Must(HasOneCreditCardPath)
                .WithMessage("Informe um cartão salvo OU os dados de um novo cartão.");
            RuleFor(x => x.Cvv).NotEmpty()
                .Matches(@"^\d{3,4}$")
                .WithMessage("CVV inválido. Use 3 ou 4 dígitos.");
        });

        // Para outros métodos, esses campos não devem vir preenchidos.
        When(c => !IsCreditCard(c), () =>
        {
            RuleFor(x => x.SavedPaymentMethodId).Empty()
                .WithMessage("Esse método de pagamento não aceita cartão salvo.");
            RuleFor(x => x.CardData).Null()
                .WithMessage("Esse método de pagamento não aceita dados de cartão.");
        });
    }

    private static bool IsCreditCard(CreatePaymentCommand c) =>
        string.Equals(c.Method, "CreditCard", StringComparison.OrdinalIgnoreCase);

    private static bool HasOneCreditCardPath(CreatePaymentCommand c) =>
        c.SavedPaymentMethodId.HasValue ^ c.CardData is not null;
}

internal sealed class CreatePaymentCommandHandler : ICommandHandler<CreatePaymentCommand, Guid>
{
    private readonly IPaymentRepository _payments;
    private readonly IOrderRepository _orders;
    private readonly ISavedPaymentMethodRepository _savedMethods;
    private readonly IPaymentMethodVault _vault;
    private readonly IPaymentApprovalService _approval;
    private readonly IResilienceExecutor _resilience;
    private readonly IOperationalIssueService _issueService;
    private readonly Store.Application.FeatureFlags.IFeatureFlagService _featureFlags;
    private readonly IIdempotencyService _idempotency;
    private readonly IIdempotencyContext _idempotencyContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreatePaymentCommand> _validator;
    private readonly ILogger<CreatePaymentCommandHandler> _logger;

    public CreatePaymentCommandHandler(
        IPaymentRepository payments,
        IOrderRepository orders,
        ISavedPaymentMethodRepository savedMethods,
        IPaymentMethodVault vault,
        IPaymentApprovalService approval,
        IResilienceExecutor resilience,
        IOperationalIssueService issueService,
        Store.Application.FeatureFlags.IFeatureFlagService featureFlags,
        IIdempotencyService idempotency,
        IIdempotencyContext idempotencyContext,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<CreatePaymentCommand> validator,
        ILogger<CreatePaymentCommandHandler> logger)
    {
        _payments = payments;
        _orders = orders;
        _savedMethods = savedMethods;
        _vault = vault;
        _approval = approval;
        _resilience = resilience;
        _issueService = issueService;
        _featureFlags = featureFlags;
        _idempotency = idempotency;
        _idempotencyContext = idempotencyContext;
        _currentUser = currentUser;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Guid> HandleAsync(CreatePaymentCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // KILL SWITCH (ADR-046): pagamento pode ser pausado operacionalmente (ex.: gateway
        // instável). Bloqueio intencional — não é falha técnica. Backend é a fonte da verdade.
        const string paymentUnavailable = "Pagamento temporariamente indisponível. Tente novamente mais tarde.";
        await _featureFlags.RequireEnabledAsync(
            Store.Application.FeatureFlags.FeatureFlagKeys.Payments.Enabled, paymentUnavailable, cancellationToken);
        await _featureFlags.RequireEnabledAsync(
            Store.Application.FeatureFlags.FeatureFlagKeys.Payments.FastCheckoutEnabled, paymentUnavailable, cancellationToken);

        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        // IDEMPOTÊNCIA por header (ADR-040): replay do mesmo PaymentId; payload
        // diferente com a mesma key → 409 (no BeginAsync).
        var idemKey = _idempotencyContext.Key;
        if (idemKey is not null)
        {
            var begin = await _idempotency.BeginAsync(
                IdempotencyScopes.PaymentCreate, idemKey,
                IdempotencyHash.Of(command.OrderId, command.Method), cancellationToken);
            if (begin.Outcome == IdempotencyOutcome.AlreadyCompleted && begin.ReferenceId is { } existingId)
                return existingId;
            if (begin.Outcome == IdempotencyOutcome.InProgress)
                throw new IdempotencyInProgressException();
        }

        // DEDUP de pagamento ativo (ADR-040): repetir o create (sem header) retorna o
        // pagamento ativo existente em vez de criar outro. O índice único parcial
        // "1 pagamento ativo por pedido" é a última linha sob concorrência.
        var existingActive = await _payments.GetActiveByOrderIdAsync(order.Id, cancellationToken);
        if (existingActive is not null)
        {
            if (idemKey is not null)
                await _idempotency.CompleteAsync(
                    IdempotencyScopes.PaymentCreate, idemKey, "Payment", existingActive.Id, cancellationToken);
            _logger.LogEvent(LogEvents.PaymentDuplicateBlocked, "Pagamento ativo já existe para o pedido.",
                new Dictionary<string, object?>
                {
                    [LogFields.OrderId] = order.Id,
                    [LogFields.PaymentId] = existingActive.Id,
                });
            return existingActive.Id;
        }

        if (order.Status != OrderStatus.Created && order.Status != OrderStatus.AwaitingPayment)
            throw new ValidationException($"Pedido em status '{order.Status}' não aceita novos pagamentos.");

        if (order.Status == OrderStatus.Created)
            order.MarkAsAwaitingPayment();

        var payment = new Payment(order.Id, order.Total, command.Method, _clock.UtcNow);
        _payments.Add(payment);
        _orders.Update(order);

        // Persiste o pagamento Pending + o pedido AwaitingPayment antes de qualquer
        // aprovação — o IPaymentApprovalService carrega o pagamento por id.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Concluída a criação: registra a referência para repetir a resposta (ADR-040).
        if (idemKey is not null)
            await _idempotency.CompleteAsync(
                IdempotencyScopes.PaymentCreate, idemKey, "Payment", payment.Id, cancellationToken);

        // Apenas CreditCard passa pelo vault. Outros métodos ficam Pending —
        // serão aprovados via simulate-approval/webhook (gateway fake atual).
        if (string.Equals(command.Method, "CreditCard", StringComparison.OrdinalIgnoreCase))
        {
            var card = await ResolveAliasTokenAsync(command, cancellationToken);

            // SNAPSHOT histórico do pagamento (ADR-037) — só dado seguro (bandeira/last4).
            payment.SetPaymentSnapshot("Vault", installments: null, card.Brand, card.Last4);

            // ADR-039 — idempotência: a key estável evita cobrança dupla em retries.
            var idempotencyKey = $"payment:{payment.Id}";
            VaultChargeResult charge;
            try
            {
                charge = await _resilience.ExecuteAsync(
                    ResiliencePipelines.Payment,
                    "vault-charge",
                    token => _vault.ChargeAsync(card.AliasToken, command.Cvv!, order.Total, idempotencyKey, token),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                // ADR-039 — cobrança INCERTA (timeout/transitório após retries): NÃO
                // recusa nem aprova. Mantém Pending, sinaliza reconciliação e abre issue.
                // Um job consulta o provider depois para regularizar (sem recobrar).
                payment.FlagForReconciliation($"Cobrança incerta: {ex.Message}", _clock.UtcNow);
                _payments.Update(payment);
                await _issueService.RaiseAsync(
                    order.Id,
                    OperationalIssueType.PaymentReconciliationRequired,
                    OperationalIssueSeverity.High,
                    "Cobrança ficou incerta (timeout/erro do provider). Reconciliação pendente — não recobrar.",
                    cancellationToken,
                    paymentId: payment.Id);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                _logger.LogWarning(ex,
                    "Payment {Id} em reconciliação (cobrança incerta, order={OrderId}).", payment.Id, order.Id);
                return payment.Id;
            }

            if (charge.Approved)
            {
                // ADR-034 — aprovação passa pela MESMA regra do simulate/webhook:
                // consome reserva, paga o pedido e cria o frete. Corrige o achado em
                // que o cartão aprovado não consumia reserva (oversell silencioso).
                await _approval.ApproveAsync(new PaymentApprovalRequest(payment.Id), cancellationToken);
            }
            else
            {
                payment.Refuse(charge.RefusalReason ?? "Pagamento recusado.", _clock.UtcNow);
                _payments.Update(payment);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        _logger.LogEvent(LogEvents.PaymentCreated, "Pagamento criado.",
            new Dictionary<string, object?>
            {
                [LogFields.PaymentId] = payment.Id,
                [LogFields.OrderId] = order.Id,
                [LogFields.OrderNumber] = order.OrderNumber,
                [LogFields.Status] = payment.Status.ToString(),
                [LogFields.Amount] = payment.Amount.Amount,
            });

        return payment.Id;
    }

    private async Task<CardChargeContext> ResolveAliasTokenAsync(
        CreatePaymentCommand command,
        CancellationToken cancellationToken)
    {
        if (command.SavedPaymentMethodId is { } id)
        {
            var saved = await _savedMethods.GetByIdAsync(id, cancellationToken)
                ?? throw new NotFoundException(nameof(SavedPaymentMethod), id);

            // Anti-IDOR: o dono do cartão precisa coincidir com o customer
            // logado (admin pode bypassar — não é o fluxo do checkout).
            var isAdmin = string.Equals(_currentUser.UserRole, "Admin", StringComparison.OrdinalIgnoreCase);
            if (!isAdmin && saved.CustomerId != _currentUser.UserId)
                throw new UnauthorizedAccessException("Cartão pertence a outro cliente.");

            return new CardChargeContext(saved.AliasToken, saved.Brand, saved.Last4Digits);
        }

        // CardData branch. Vault registra; PAN sai de escopo aqui.
        var data = command.CardData!;
        var vaultResult = await _vault.RegisterCardAsync(
            new CardRegistration(data.CardNumber, data.CardholderName, data.ExpirationMonth, data.ExpirationYear),
            cancellationToken);

        if (command.SaveCard && _currentUser.UserId is { } customerId)
        {
            var newSaved = new SavedPaymentMethod(
                customerId,
                vaultResult.Brand,
                data.CardholderName,
                vaultResult.AliasToken,
                vaultResult.Last4Digits,
                data.ExpirationMonth,
                data.ExpirationYear,
                isDefault: false,
                _clock.UtcNow);
            _savedMethods.Add(newSaved);
        }

        // Para guest checkout (CustomerId null) ou !SaveCard, o alias é descartado
        // após o ChargeAsync — sai de escopo no fim do método.
        return new CardChargeContext(vaultResult.AliasToken, vaultResult.Brand, vaultResult.Last4Digits);
    }
}
