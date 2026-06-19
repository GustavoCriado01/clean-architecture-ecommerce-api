namespace Store.Application.Common;

/// <summary>
/// Configuração de privacidade/LGPD (ADR-045). As versões dos textos são gravadas
/// no aceite do cliente (cadastro) para rastreabilidade — quando os textos mudarem,
/// suba a versão. A frase de confirmação de exclusão é validada no backend.
/// </summary>
public sealed class PrivacyOptions
{
    public const string SectionName = "Privacy";

    public string TermsVersion { get; set; } = "1.0";
    public string PrivacyPolicyVersion { get; set; } = "1.0";

    /// <summary>Frase exata que o cliente digita para confirmar a exclusão da conta.</summary>
    public string DeletionConfirmationPhrase { get; set; } = "EXCLUIR MINHA CONTA";
}
