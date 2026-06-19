namespace Store.Application.Notifications;

/// <summary>
/// Opções específicas dos handlers de e-mail da Application. Mantida aqui
/// (não em <c>Store.Infrastructure</c>) para que os handlers não dependam da
/// camada de infraestrutura. O <c>AdminAddress</c> é configurado no mesmo
/// bloco <c>Email</c> do appsettings.
/// </summary>
public sealed class EmailNotificationOptions
{
    public const string SectionName = "Email";

    public string? AdminAddress { get; set; }

    /// <summary>
    /// Fuso horário do negócio usado para delimitar o "dia" dos relatórios
    /// (ex.: resumo comercial). O agendamento do job já roda neste fuso; a
    /// janela de consulta precisa do mesmo fuso, senão o dia em UTC não bate
    /// com o dia comercial. Default: horário de Brasília.
    /// </summary>
    public string ReportingTimeZoneId { get; set; } = "America/Sao_Paulo";
}
