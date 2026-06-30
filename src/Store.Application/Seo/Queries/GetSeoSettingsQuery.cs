using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Seo;

namespace Store.Application.Seo.Queries;

/// <summary>
/// Todas as páginas de SEO do catálogo, preenchendo com vazio as que ainda não
/// foram editadas. Serve tanto o admin (editar) quanto o storefront (aplicar meta).
/// </summary>
public sealed record GetSeoSettingsQuery : IQuery<SeoSettingsDto>;

internal sealed class GetSeoSettingsQueryHandler : IQueryHandler<GetSeoSettingsQuery, SeoSettingsDto>
{
    private readonly ISeoSettingRepository _repository;

    public GetSeoSettingsQueryHandler(ISeoSettingRepository repository) => _repository = repository;

    public async Task<SeoSettingsDto> HandleAsync(GetSeoSettingsQuery query, CancellationToken cancellationToken)
    {
        var existing = (await _repository.ListAsync(cancellationToken))
            .ToDictionary(s => s.PageKey);

        var pages = SeoPages.All
            .Select(key => existing.TryGetValue(key, out var s)
                ? new SeoSettingDto(s.PageKey, s.Title, s.Description, s.OgImageUrl)
                : new SeoSettingDto(key, null, null, null))
            .ToList();

        return new SeoSettingsDto(pages);
    }
}
