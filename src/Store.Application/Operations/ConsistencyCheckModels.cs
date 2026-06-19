namespace Store.Application.Operations;

/// <summary>Classificação da ação tomada pelo job de consistência para cada inconsistência (ADR-043).</summary>
public enum ConsistencyAction
{
    NoOp,
    AutoFixed,
    IssueCreated,
    AlertCreated,
    RetryScheduled,
    ManualReviewRequired,
    Failed,
}

/// <summary>
/// Resumo estruturado de uma execução do job de consistência (ADR-043). Não é persistido
/// (sem tabela na v1) — é logado e retornado para observabilidade.
/// </summary>
public sealed class ConsistencyCheckSummary
{
    public Guid RunId { get; } = Guid.NewGuid();
    public bool DryRun { get; init; }

    public int Scanned { get; set; }
    public int AutoFixed { get; set; }
    public int IssuesCreated { get; set; }
    public int AlertsCreated { get; set; }
    public int RetryScheduled { get; set; }
    public int ManualReviewRequired { get; set; }
    public int Failed { get; set; }

    public void Register(ConsistencyAction action)
    {
        switch (action)
        {
            case ConsistencyAction.AutoFixed: AutoFixed++; break;
            case ConsistencyAction.IssueCreated: IssuesCreated++; break;
            case ConsistencyAction.AlertCreated: AlertsCreated++; break;
            case ConsistencyAction.RetryScheduled: RetryScheduled++; break;
            case ConsistencyAction.ManualReviewRequired: ManualReviewRequired++; break;
            case ConsistencyAction.Failed: Failed++; break;
        }
    }
}
