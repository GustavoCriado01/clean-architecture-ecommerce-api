namespace Store.Application.Common;

/// <summary>
/// Lançada quando uma operação é bloqueada porque a feature flag correspondente está
/// desligada (ADR-046). É um **kill switch intencional**, não um erro técnico — a API
/// mapeia para 409 com <c>code=feature_disabled</c> e uma mensagem amigável; não gera
/// retry nem trata como falha de provider.
/// </summary>
public sealed class FeatureDisabledException : Exception
{
    public string FlagKey { get; }

    public FeatureDisabledException(string flagKey, string message) : base(message) => FlagKey = flagKey;
}
