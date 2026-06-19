namespace Store.Application.Emails.Dtos;

/// <summary>Identificação enxuta de um template para popular seletores no admin.</summary>
public sealed record EmailTemplateSummaryDto(string Key, string Name);
