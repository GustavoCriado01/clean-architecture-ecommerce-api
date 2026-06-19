using Store.Application.Common;
using Store.Domain.Operations;

namespace Store.Application.Abstractions.Persistence;

public interface IOperationalAlertRepository
{
    Task<OperationalAlert?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Alerta ATIVO (Open/Acknowledged) com a chave — usado para deduplicar.</summary>
    Task<OperationalAlert?> GetActiveByDedupKeyAsync(string dedupKey, CancellationToken cancellationToken);

    /// <summary>Alerta mais recente (qualquer status) com a chave — base do reopen com cooldown.</summary>
    Task<OperationalAlert?> GetMostRecentByDedupKeyAsync(string dedupKey, CancellationToken cancellationToken);

    /// <summary>Alertas ativos (Open/Acknowledged) de um tipo — ex.: espelho de issues para auto-resolver.</summary>
    Task<IReadOnlyList<OperationalAlert>> GetActiveByTypeAsync(
        OperationalAlertType type, int batchSize, CancellationToken cancellationToken);

    Task<PagedResult<OperationalAlert>> SearchAsync(
        OperationalAlertFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    /// <summary>Contadores para os cards/badge (críticos abertos, abertos totais, novos 24h).</summary>
    Task<OperationalAlertSummary> GetSummaryAsync(DateTime since, CancellationToken cancellationToken);

    void Add(OperationalAlert alert);
    void Update(OperationalAlert alert);
}

/// <summary>Resumo agregado de alertas (ADR-041) — cards do Admin/Dashboard + badge.</summary>
public sealed record OperationalAlertSummary(
    int OpenTotal,
    int CriticalOpen,
    int WarningOpen,
    int NewLast24h);
