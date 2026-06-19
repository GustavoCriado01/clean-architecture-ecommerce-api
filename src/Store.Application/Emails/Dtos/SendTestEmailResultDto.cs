namespace Store.Application.Emails.Dtos;

/// <summary>Resultado do disparo de teste: log criado + destinatário/template.</summary>
public sealed record SendTestEmailResultDto(Guid EmailLogId, string TemplateKey, string To);
