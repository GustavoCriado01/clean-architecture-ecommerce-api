namespace Store.Application.Common;

/// <summary>
/// Configuração do motor de recuperação de carrinho abandonado (Options Pattern,
/// seção <c>Jobs:AbandonedCart</c>). Nesta v1 não há tela no Admin — tudo vem do
/// appsettings/variáveis de ambiente (evolução futura: tela em StoreSettings com
/// auditoria administrativa).
/// </summary>
public sealed class AbandonedCartOptions
{
    public const string SectionName = "Jobs:AbandonedCart";

    /// <summary>Liga/desliga a recuperação. Default: ligado.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Tempo sem atualização do carrinho para considerá-lo abandonado.</summary>
    public TimeSpan AbandonedAfter { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Validade do token/link de recuperação.</summary>
    public TimeSpan TokenLifetime { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Máximo de e-mails por carrinho. Nesta v1 é sempre 1.</summary>
    public int MaxEmailsPerCart { get; set; } = 1;

    /// <summary>Quantidade máxima de carrinhos processados por execução do job.</summary>
    public int BatchSize { get; set; } = 100;
}
