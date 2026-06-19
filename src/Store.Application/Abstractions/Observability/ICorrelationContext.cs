namespace Store.Application.Abstractions.Observability;

/// <summary>
/// Acesso ao <c>CorrelationId</c> da execução atual (ADR-049), válido tanto em
/// requisição HTTP quanto em job do Worker. Implementado sobre <c>AsyncLocal</c>,
/// então qualquer handler/serviço da Application/Infrastructure consegue carimbar o
/// mesmo id em logs, <c>ProblemDetails</c> e entidades operacionais (issue/alerta/e-mail).
/// </summary>
public interface ICorrelationContext
{
    /// <summary>CorrelationId atual; nunca nulo (cai em um valor neutro fora de escopo).</summary>
    string CorrelationId { get; }

    /// <summary>True quando há um correlationId definido para a execução atual.</summary>
    bool HasValue { get; }

    /// <summary>
    /// Define o correlationId para o fluxo lógico atual. Devolve um <see cref="IDisposable"/>
    /// que restaura o valor anterior — use com <c>using</c> no middleware/job filter.
    /// </summary>
    IDisposable BeginScope(string correlationId);
}
