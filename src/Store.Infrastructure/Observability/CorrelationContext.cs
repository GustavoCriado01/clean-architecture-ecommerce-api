using Store.Application.Abstractions.Observability;

namespace Store.Infrastructure.Observability;

/// <summary>
/// Implementação de <see cref="ICorrelationContext"/> sobre <c>AsyncLocal</c> (ADR-049).
/// Funciona em qualquer fluxo (request HTTP ou job do Worker): quem inicia a execução
/// (middleware de correlação / filtro de job) chama <see cref="BeginScope"/>, e todo o
/// código abaixo na mesma cadeia assíncrona enxerga o mesmo <see cref="CorrelationId"/>.
/// Registrada como singleton.
/// </summary>
public sealed class CorrelationContext : ICorrelationContext
{
    public const string None = "no-correlation";

    private static readonly AsyncLocal<string?> _current = new();

    public string CorrelationId => _current.Value ?? None;

    public bool HasValue => _current.Value is not null;

    public IDisposable BeginScope(string correlationId)
    {
        var previous = _current.Value;
        _current.Value = string.IsNullOrWhiteSpace(correlationId) ? None : correlationId;
        return new Restore(previous);
    }

    private sealed class Restore : IDisposable
    {
        private readonly string? _previous;
        private bool _disposed;
        public Restore(string? previous) => _previous = previous;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _current.Value = _previous;
        }
    }
}
