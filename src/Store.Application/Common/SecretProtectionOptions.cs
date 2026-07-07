namespace Store.Application.Common;

/// <summary>
/// Configuração da proteção de segredos em repouso (ADR-054), seção "SecretProtection".
/// A chave NÃO fica em appsettings — vem de variável de ambiente
/// (<c>SecretProtection__Key</c>) em homologação/produção.
/// </summary>
public sealed class SecretProtectionOptions
{
    public const string SectionName = "SecretProtection";

    /// <summary>
    /// Chave simétrica de 256 bits em Base64 (32 bytes). Vazio em dev → deriva uma
    /// chave determinística de desenvolvimento (com aviso). Obrigatória em produção.
    /// </summary>
    public string? Key { get; set; }
}
