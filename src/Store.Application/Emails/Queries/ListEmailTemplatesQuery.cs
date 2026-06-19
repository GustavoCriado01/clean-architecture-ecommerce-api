using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Emails.Dtos;

namespace Store.Application.Emails.Queries;

/// <summary>Lista os templates ativos (chave + nome) para seleção no admin.</summary>
public sealed record ListEmailTemplatesQuery : IQuery<IReadOnlyList<EmailTemplateSummaryDto>>;

internal sealed class ListEmailTemplatesQueryHandler
    : IQueryHandler<ListEmailTemplatesQuery, IReadOnlyList<EmailTemplateSummaryDto>>
{
    private readonly IEmailTemplateRepository _templates;

    public ListEmailTemplatesQueryHandler(IEmailTemplateRepository templates)
    {
        _templates = templates;
    }

    public async Task<IReadOnlyList<EmailTemplateSummaryDto>> HandleAsync(
        ListEmailTemplatesQuery query, CancellationToken cancellationToken)
    {
        var all = await _templates.ListAsync(cancellationToken);
        return all
            .Where(t => t.IsActive)
            .Select(t => new EmailTemplateSummaryDto(t.Key, t.Name))
            .ToList();
    }
}
