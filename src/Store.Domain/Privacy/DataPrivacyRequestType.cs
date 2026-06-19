namespace Store.Domain.Privacy;

/// <summary>
/// Tipo de solicitação de privacidade (LGPD, ADR-045). Na v1 só
/// <see cref="AccountDeletion"/> é exposto ao cliente; os demais ficam preparados
/// para evolução (exportação de dados, retirada de consentimento dedicada).
/// </summary>
public enum DataPrivacyRequestType
{
    /// <summary>Exclusão de conta → anonimização após aprovação do Admin.</summary>
    AccountDeletion = 1,

    /// <summary>Anonimização direta (reservado para uso administrativo futuro).</summary>
    DataAnonymization = 2,

    /// <summary>Exportação de dados pessoais (futuro).</summary>
    DataExport = 3,

    /// <summary>Retirada de consentimento como solicitação formal (futuro).</summary>
    ConsentWithdrawal = 4,
}
