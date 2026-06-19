namespace Store.Application.Common;

/// <summary>
/// Exportação bloqueada por exceder o limite de linhas (ADR-047). API → 409/422 com
/// <c>code=export_limit_exceeded</c> e mensagem clara pedindo para refinar os filtros.
/// </summary>
public sealed class ExportLimitExceededException : Exception
{
    public int Limit { get; }
    public ExportLimitExceededException(int limit)
        : base($"A exportação excede o limite de {limit:N0} registros. Refine os filtros e tente novamente.")
        => Limit = limit;
}

/// <summary>
/// Exportação desabilitada por configuração (<c>AdminExports:Enabled=false</c>) — ADR-047.
/// </summary>
public sealed class ExportDisabledException : Exception
{
    public ExportDisabledException() : base("A exportação de dados está temporariamente desabilitada.") { }
}
