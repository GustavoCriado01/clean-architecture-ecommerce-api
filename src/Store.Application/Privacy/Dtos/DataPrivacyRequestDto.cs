namespace Store.Application.Privacy.Dtos;

/// <summary>Solicitação LGPD para o painel Admin (lista/detalhe).</summary>
public sealed record DataPrivacyRequestDto(
    Guid Id,
    Guid CustomerId,
    string Type,
    string Status,
    DateTime RequestedAt,
    DateTime? ProcessedAt,
    Guid? ProcessedByAdminUserId,
    string? RejectionReason,
    string? Notes,
    string CustomerNameSnapshot,
    string CustomerEmailSnapshot,
    bool CustomerIsAnonymized,
    DateTime CreatedAt,
    DateTime UpdatedAt);
