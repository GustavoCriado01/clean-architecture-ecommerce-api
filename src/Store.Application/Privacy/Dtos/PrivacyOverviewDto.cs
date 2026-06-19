namespace Store.Application.Privacy.Dtos;

/// <summary>Visão de privacidade do próprio cliente (área "Privacidade e dados").</summary>
public sealed record PrivacyOverviewDto(
    bool AcceptsMarketingEmails,
    DateTime? MarketingConsentAcceptedAt,
    DateTime? TermsAcceptedAt,
    string? TermsVersion,
    DateTime? PrivacyPolicyAcceptedAt,
    string? PrivacyPolicyVersion,
    bool IsAnonymized,
    DateTime? DeletionRequestedAt,
    PrivacyRequestSummaryDto? LatestRequest);

/// <summary>Resumo da solicitação mais recente do cliente (status para a UI).</summary>
public sealed record PrivacyRequestSummaryDto(
    Guid Id,
    string Type,
    string Status,
    DateTime RequestedAt,
    DateTime? ProcessedAt,
    string? RejectionReason);
