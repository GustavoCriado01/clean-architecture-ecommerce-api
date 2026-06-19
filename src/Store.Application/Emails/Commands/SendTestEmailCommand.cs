using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Emails.Dtos;
using Store.Application.Reports;
using Store.Domain.Customers;
using Store.Domain.Emails;

namespace Store.Application.Emails.Commands;

/// <summary>
/// Dispara um e-mail de <b>teste</b> com um template real para um cliente real.
/// Os dados do cliente (nome/e-mail) são reais; os demais placeholders recebem
/// valores de exemplo plausíveis, de modo que qualquer template renderize
/// completo. Passa pelo pipeline normal (EmailLog + fila Hangfire + provider),
/// então a entrega segue a configuração do provider (Fake em Dev, Resend real).
/// </summary>
public sealed record SendTestEmailCommand(string TemplateKey, Guid CustomerId)
    : ICommand<SendTestEmailResultDto>;

internal sealed class SendTestEmailCommandValidator : AbstractValidator<SendTestEmailCommand>
{
    public SendTestEmailCommandValidator()
    {
        RuleFor(x => x.TemplateKey).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}

internal sealed class SendTestEmailCommandHandler
    : ICommandHandler<SendTestEmailCommand, SendTestEmailResultDto>
{
    private readonly IEmailTemplateRepository _templates;
    private readonly ICustomerRepository _customers;
    private readonly IEmailDispatcher _email;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<SendTestEmailCommand> _validator;

    public SendTestEmailCommandHandler(
        IEmailTemplateRepository templates,
        ICustomerRepository customers,
        IEmailDispatcher email,
        IDateTimeProvider clock,
        IValidator<SendTestEmailCommand> validator)
    {
        _templates = templates;
        _customers = customers;
        _email = email;
        _clock = clock;
        _validator = validator;
    }

    public async Task<SendTestEmailResultDto> HandleAsync(
        SendTestEmailCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var template = await _templates.GetByKeyAsync(command.TemplateKey, cancellationToken);
        if (template is null || !template.IsActive)
            throw new NotFoundException(nameof(EmailTemplate), command.TemplateKey);

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        var model = BuildSampleModel(customer.Name, customer.Email.Value, _clock.UtcNow);

        var emailLogId = await _email.EnqueueAsync(
            template.Key,
            customer.Email.Value,
            model,
            correlationId: "test-send",
            cancellationToken);

        return new SendTestEmailResultDto(emailLogId, template.Key, customer.Email.Value);
    }

    /// <summary>
    /// Modelo abrangente: nome/e-mail reais do cliente + valores de exemplo para
    /// todos os demais placeholders usados pelos templates (incl. HTML de
    /// relatórios), garantindo render completo independentemente do template.
    /// </summary>
    private static Dictionary<string, string> BuildSampleModel(string customerName, string customerEmail, DateTime now)
    {
        var itemsHtml =
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
            + "style=\"border:1px solid #e8edf3; border-radius:10px; overflow:hidden;\">"
            + "<tr><th align=\"left\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Produto</th>"
            + "<th align=\"left\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">SKU</th>"
            + "<th align=\"right\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Estoque</th></tr>"
            + "<tr><td style=\"padding:10px 12px; border-top:1px solid #eef2f7;\">Camiseta Básica</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; color:#64748b;\">CAM-001</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:right;\">"
            + "<span style=\"padding:2px 10px; border-radius:999px; background:#fee2e2; color:#b91c1c; font-weight:700;\">0</span></td></tr></table>";

        var bodyHtml = CommercialSummaryHtml.Dashboard(
            ordersCount: 8,
            revenue: "R$ 2.480,00",
            statusCounts: new[] { ("Pagos", 5), ("Preparando", 2), ("Enviados", 1), ("Entregues", 0), ("Cancelados", 0) },
            products: new[] { ("Camiseta Básica", 6), ("Caneca Cerâmica", 3) });

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["customerName"] = customerName,
            ["customerEmail"] = customerEmail,
            ["orderNumber"] = "ORD-2048",
            ["total"] = "289,90",
            ["trackingCode"] = "BR123456789BR",
            ["reason"] = "Pagamento não aprovado pela operadora",
            ["code"] = "145314",
            ["threshold"] = "5",
            ["restocked"] = "3",
            ["date"] = now.ToString("yyyy-MM-dd"),
            ["itemsHtml"] = itemsHtml,
            ["itemsText"] = "- Camiseta Básica (SKU CAM-001) — estoque 0",
            ["bodyHtml"] = bodyHtml,
            ["bodyText"] = "Pedidos: 8 | Faturamento: R$ 2.480,00",
        };
    }
}
