namespace Store.Application.Operations;

/// <summary>
/// Detecção periódica de alertas operacionais (ADR-041), disparada pelo Worker.
/// Idempotente (dedup), respeita thresholds e é resiliente a item ruim (não derruba
/// o lote por causa de um candidato problemático).
/// </summary>
public interface IOperationalAlertDetectionService
{
    /// <summary>Varre as fontes e emite/atualiza alertas. Retorna quantos foram processados.</summary>
    Task<int> DetectAsync(int batchSize, CancellationToken cancellationToken);
}
